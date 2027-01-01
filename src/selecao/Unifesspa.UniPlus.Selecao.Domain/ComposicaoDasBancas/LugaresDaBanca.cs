namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O lugar por onde uma pessoa vota na banca.</summary>
/// <param name="LugarId">A primeira designação do lugar, que o identifica mesmo depois de outra pessoa ser designada para ele.</param>
/// <param name="DesignacaoDeQuemVotaId">A designação de quem vota: a do titular ou a do suplente que o substitui.</param>
/// <param name="FuncaoDoVoto">
/// A função do lugar. O vice que substitui a presidência vota como vice-presidência, salvo quando vota pelo lugar da presidência.
/// O suplente que vota pelo lugar da presidência vota como integrante, e o voto dele não desempata.
/// </param>
public sealed record LugarDeVoto(Guid LugarId, Guid DesignacaoDeQuemVotaId, FuncaoNaBanca FuncaoDoVoto);

/// <summary>Um período contínuo em que uma designação ocupou um lugar da banca, tenha ou não como votar por ele.</summary>
/// <param name="LugarId">A primeira designação do lugar.</param>
/// <param name="DesignacaoId">A designação do titular ou a do suplente que o substitui.</param>
/// <param name="IntegrouDe">O começo da ocupação.</param>
/// <param name="IntegrouAte">O fim da ocupação; igual ao começo quando ela começa no último instante do período consultado.</param>
public sealed record LugarOcupado(Guid LugarId, Guid DesignacaoId, DateTimeOffset IntegrouDe, DateTimeOffset IntegrouAte)
{
    public override string ToString() => nameof(LugarOcupado);
}

/// <summary>
/// Os lugares dos titulares da banca num instante e quem vota por eles (UNI-REQ-0276 e UNI-REQ-0648). Enquanto o vice
/// substitui a presidência, ele vota só pelo próprio lugar, e pelo da presidência vota o suplente registrado para substituir o vice,
/// se houver. A única exceção depende dos votos já dados e está em <see cref="ComOsVotosDados"/>.
/// </summary>
public sealed class LugaresDaBanca
{
    private readonly List<DesignacaoNaBanca> _designacoes;
    private readonly List<SubstituicaoNaBanca> _substituicoes;
    private readonly DateTimeOffset _instante;
    private readonly List<DesignacaoNaBanca> _vigentes;
    private readonly List<SubstituicaoNaBanca> _substituicoesEmCurso;
    private readonly List<SubstituicaoNaBanca> _substituicoesDaPresidenciaPeloVice;
    private readonly Dictionary<Guid, Guid> _lugarPorDesignacao;
    private readonly DesignacaoNaBanca? _quemExerceAPresidencia;
    private readonly List<(PessoaDaBanca Pessoa, LugarDeVoto Lugar)> _quemVota;

    private LugaresDaBanca(ComposicaoDaBanca composicao, DateTimeOffset instante)
    {
        BancaId = composicao.BancaId;
        _instante = instante;
        _designacoes = [.. composicao.Designacoes];
        _substituicoes = [.. composicao.Substituicoes];
        _vigentes = [.. _designacoes.Where(d => d.VigenteEm(instante))];
        _substituicoesEmCurso = [.. _substituicoes.Where(SubstituicaoNaBanca.EmCursoNoInstante(instante).Compile(preferInterpretation: true))];
        _substituicoesDaPresidenciaPeloVice = [.. SubstituicoesDaPresidenciaPeloVice(composicao)];
        _lugarPorDesignacao = IdentificarLugares(composicao.Designacoes);
        _quemExerceAPresidencia = QuemExerceAPresidencia();
        _quemVota = [.. TitularesVigentes.SelectMany(VotoPeloLugarDe)];
        LugarDeQuemExerceAPresidencia = _quemExerceAPresidencia is { } designacao ? _lugarPorDesignacao[designacao.Id] : null;
    }

    private LugaresDaBanca(LugaresDaBanca semOsVotos, DesignacaoNaBanca? quemExerceAPresidencia, Guid? lugarDaPresidencia,
        List<(PessoaDaBanca Pessoa, LugarDeVoto Lugar)> quemVota)
    {
        BancaId = semOsVotos.BancaId;
        _instante = semOsVotos._instante;
        _designacoes = semOsVotos._designacoes;
        _substituicoes = semOsVotos._substituicoes;
        _vigentes = semOsVotos._vigentes;
        _substituicoesEmCurso = semOsVotos._substituicoesEmCurso;
        _substituicoesDaPresidenciaPeloVice = semOsVotos._substituicoesDaPresidenciaPeloVice;
        _lugarPorDesignacao = semOsVotos._lugarPorDesignacao;
        _quemExerceAPresidencia = quemExerceAPresidencia;
        _quemVota = quemVota;
        LugarDeQuemExerceAPresidencia = lugarDaPresidencia;
    }

    /// <summary>A banca a que os lugares pertencem.</summary>
    internal Guid BancaId { get; }

    /// <param name="composicao">A composição da banca.</param>
    /// <param name="instante">O instante do ato em curso, e não uma data passada: vale toda substituição já carregada.</param>
    public static LugaresDaBanca Em(ComposicaoDaBanca composicao, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(composicao);
        return new(composicao, instante);
    }

    /// <summary>
    /// Os lugares como ficam depois dos votos que contam. O vice que substitui a presidência passa a votar pelo lugar dela quando
    /// outra pessoa já votou pelo dele, e continua ali se o voto dele já está nesse lugar; o suplente do vice vota então pelo lugar do
    /// vice. Se a titular volta depois de o vice ou o suplente votar pelo lugar dela, esse voto vale, e quem o deu não vota de novo
    /// por lugar nenhum.
    /// </summary>
    /// <param name="quemVotouPorLugar">A pessoa do voto que conta em cada lugar já votado.</param>
    internal LugaresDaBanca ComOsVotosDados(IReadOnlyDictionary<Guid, PessoaDaBanca> quemVotouPorLugar)
    {
        ArgumentNullException.ThrowIfNull(quemVotouPorLugar);
        if (TitularesVigentes.SingleOrDefault(EhPresidencia) is not { } presidencia) { return this; }
        Guid lugarDaPresidencia = _lugarPorDesignacao[presidencia.Id];
        if (_quemExerceAPresidencia is not { FuncaoNaBanca: FuncaoNaBanca.VicePresidencia } vice)
        {
            return SemQuemJaVotouPelaPresidencia(quemVotouPorLugar, lugarDaPresidencia);
        }

        Guid lugarDoVice = _lugarPorDesignacao[vice.Id];
        bool outraPessoaVotouPeloVice = quemVotouPorLugar.ContainsKey(lugarDoVice) && !VotouPeloLugar(quemVotouPorLugar, lugarDoVice, vice);
        return outraPessoaVotouPeloVice || VotouPeloLugar(quemVotouPorLugar, lugarDaPresidencia, vice)
            ? ComOVicePelaPresidencia(vice, lugarDoVice, lugarDaPresidencia)
            : this;
    }

    // Com a titular de volta, o vice ou o suplente que votou pelo lugar da presidência já deu o voto dele.
    private LugaresDaBanca SemQuemJaVotouPelaPresidencia(IReadOnlyDictionary<Guid, PessoaDaBanca> quemVotouPorLugar, Guid lugarDaPresidencia) =>
        _vigentes.Find(designacao => (designacao.FuncaoNaBanca == FuncaoNaBanca.VicePresidencia || !EhTitular(designacao))
            && VotouPeloLugar(quemVotouPorLugar, lugarDaPresidencia, designacao)) is { } quemVotou ? SemOVotoDe(quemVotou) : this;

    private static bool VotouPeloLugar(IReadOnlyDictionary<Guid, PessoaDaBanca> quemVotouPorLugar, Guid lugarId, DesignacaoNaBanca designacao) =>
        quemVotouPorLugar.TryGetValue(lugarId, out PessoaDaBanca? pessoa) && pessoa.EhAMesmaPessoaQue(designacao.Pessoa);

    // O vice e o suplente dele trocam de lugar.
    private LugaresDaBanca ComOVicePelaPresidencia(DesignacaoNaBanca vice, Guid lugarDoVice, Guid lugarDaPresidencia) => new(this, vice, lugarDaPresidencia,
    [
        .. _quemVota.Where(voto => voto.Lugar.LugarId != lugarDoVice && voto.Lugar.LugarId != lugarDaPresidencia),
        (vice.Pessoa, new(lugarDaPresidencia, vice.Id, FuncaoNaBanca.Presidencia)),
        .. _quemVota.Where(voto => voto.Lugar.LugarId == lugarDaPresidencia)
            .Select(voto => (voto.Pessoa, voto.Lugar with { LugarId = lugarDoVice, FuncaoDoVoto = FuncaoNaBanca.VicePresidencia })),
    ]);

    private LugaresDaBanca SemOVotoDe(DesignacaoNaBanca designacao) => new(this, _quemExerceAPresidencia, LugarDeQuemExerceAPresidencia,
        [.. _quemVota.Where(voto => voto.Lugar.DesignacaoDeQuemVotaId != designacao.Id)]);

    /// <summary>O lugar por onde a pessoa vota no instante; nulo quando ela não vota.</summary>
    internal LugarDeVoto? DaPessoa(PessoaDaBanca pessoa)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        return _quemVota.SingleOrDefault(voto => voto.Pessoa.EhAMesmaPessoaQue(pessoa)).Lugar;
    }

    /// <summary>
    /// Se alguma das pessoas atua na banca no instante, como titular que não está substituído ou como quem substitui.
    /// </summary>
    internal bool TemEmExercicioAlgumaDe(IReadOnlyCollection<PessoaDaBanca> pessoas) =>
        _vigentes.Where(EstaEmExercicio).Any(designacao => pessoas.Any(designacao.Pessoa.EhAMesmaPessoaQue));

    internal DesignacaoNaBanca? DesignacaoQueRespondePor(Guid designacaoId)
    {
        HashSet<Guid> visitadas = [];
        while (visitadas.Add(designacaoId))
        {
            if (_substituicoesEmCurso.Find(s => s.DesignacaoSubstituidaId == designacaoId) is { } emCurso)
            {
                designacaoId = emCurso.DesignacaoSubstitutaId;
            }
            else if (_vigentes.Find(d => d.Id == designacaoId && EstaEmExercicio(d)) is { } emExercicio) { return emExercicio; }
            else if (_substituicoes.Where(s => s.DesignacaoSubstitutaId == designacaoId && s.EncerradaEm <= _instante)
                .MaxBy(s => s.EncerradaEm) is { } encerrada) { designacaoId = encerrada.DesignacaoSubstituidaId; }
            else { return null; }
        }
        return null;
    }

    private bool EstaEmExercicio(DesignacaoNaBanca designacao) =>
        (EhTitular(designacao) && SubstituicaoDe(designacao) is null)
        || _substituicoesEmCurso.Exists(substituicao => substituicao.DesignacaoSubstitutaId == designacao.Id);

    /// <summary>
    /// O lugar por onde vota quem exerce a presidência: o da titular ou, enquanto ela é substituída, o do vice; nulo quando
    /// ninguém a exerce.
    /// </summary>
    internal Guid? LugarDeQuemExerceAPresidencia { get; }

    /// <summary>
    /// Se a designação é a do vice que, num instante passado ou no atual, substituía a presidência com a substituição já registrada.
    /// </summary>
    internal bool OViceSubstituiaAPresidencia(Guid designacaoId, DateTimeOffset instante) =>
        _substituicoesDaPresidenciaPeloVice.Where(SubstituicaoNaBanca.EmCursoNoInstante(instante).Compile())
            .Any(substituicao => substituicao.DesignacaoSubstitutaId == designacaoId && substituicao.RegistradaEm <= instante);

    /// <summary>
    /// Os lugares que têm quem vote por eles no instante, cada um com quem vota e a função do voto. O da presidência fica fora
    /// enquanto ela é substituída, salvo quando o vice ou o suplente dele vota por ele.
    /// </summary>
    internal IEnumerable<LugarDeVoto> ComQuemVote => _quemVota.Select(static voto => voto.Lugar);

    /// <summary>
    /// Quem ocupou lugar na banca em algum momento do período, com a parte de cada ocupação que cai nele: os titulares, mesmo
    /// enquanto substituídos, e os suplentes enquanto substituíam, uma vez para cada substituição. O vice que substitui a
    /// presidência aparece só no próprio lugar. Quem saiu no instante do começo fica fora; quem entrou no do fim fica dentro.
    /// </summary>
    internal IReadOnlyList<LugarOcupado> OcupantesEntre(DateTimeOffset inicio, DateTimeOffset fim) =>
    [
        .. OcupacoesDosTitulares().Concat(OcupacoesDosSuplentes())
            .Where(ocupacao => OcupouNoPeriodo(ocupacao, inicio, fim))
            .Select(ocupacao => ocupacao with { IntegrouDe = Maior(inicio, ocupacao.IntegrouDe), IntegrouAte = Menor(fim, ocupacao.IntegrouAte) }),
    ];

    private IEnumerable<LugarOcupado> OcupacoesDosTitulares() =>
        _designacoes.Where(d => _lugarPorDesignacao.ContainsKey(d.Id))
            .Select(d => new LugarOcupado(_lugarPorDesignacao[d.Id], d.Id, InicioDaValidade(d), FimDaValidade(d)));

    private IEnumerable<LugarOcupado> OcupacoesDosSuplentes() =>
        _substituicoes.Where(s => _lugarPorDesignacao.ContainsKey(s.DesignacaoSubstituidaId))
            .Join(_designacoes.Where(d => !EhTitular(d) && d.FoiDesignada),
                substituicao => substituicao.DesignacaoSubstitutaId, suplente => suplente.Id, OcupacaoNaSubstituicao);

    private LugarOcupado OcupacaoNaSubstituicao(SubstituicaoNaBanca substituicao, DesignacaoNaBanca substituta)
    {
        DesignacaoNaBanca substituida = _designacoes.Single(d => d.Id == substituicao.DesignacaoSubstituidaId);
        (DateTimeOffset de, DateTimeOffset ate) = ParteComum(
            (Maior(substituicao.IniciadaEm, substituicao.RegistradaEm), substituicao.EncerradaEm),
            ParteComum((InicioDaValidade(substituta), FimDaValidade(substituta)), (InicioDaValidade(substituida), FimDaValidade(substituida))));
        return new(_lugarPorDesignacao[substituida.Id], substituta.Id, de, ate);
    }

    /// <summary>
    /// A ocupação da presidência pelo vice enquanto quem ocupa o lugar dado estava no dele; nulo quando os dois períodos não se cruzam.
    /// </summary>
    internal LugarOcupado? PresidenciaDoViceSubstituidoEm(LugarOcupado noLugarDoVice) =>
        _substituicoesDaPresidenciaPeloVice.Where(s => _lugarPorDesignacao.ContainsKey(s.DesignacaoSubstituidaId)
                && FoiSubstituidaEm(s.DesignacaoSubstitutaId, noLugarDoVice))
            .Select(s => OcupacaoNaSubstituicao(s, _designacoes.Single(d => d.Id == s.DesignacaoSubstitutaId)))
            .FirstOrDefault(presidencia => SeCruzam(presidencia, noLugarDoVice));

    private bool FoiSubstituidaEm(Guid designacaoId, LugarOcupado ocupacao) =>
        _lugarPorDesignacao.GetValueOrDefault(designacaoId) == ocupacao.LugarId
        && _substituicoes.Exists(s => s.DesignacaoSubstituidaId == designacaoId && s.DesignacaoSubstitutaId == ocupacao.DesignacaoId);

    // Períodos que só se encostam não se cruzam.
    private static bool SeCruzam(LugarOcupado um, LugarOcupado outro) =>
        um.IntegrouDe < um.IntegrouAte && um.IntegrouDe < outro.IntegrouAte && um.IntegrouAte > outro.IntegrouDe;

    // Os períodos incluem o começo e excluem o fim; sem parte comum, o resultado termina antes de começar ou no mesmo instante.
    private static (DateTimeOffset De, DateTimeOffset Ate) ParteComum(
        (DateTimeOffset De, DateTimeOffset Ate) um, (DateTimeOffset De, DateTimeOffset Ate) outro) =>
        (Maior(um.De, outro.De), Menor(um.Ate, outro.Ate));

    private static bool OcupouNoPeriodo(LugarOcupado ocupacao, DateTimeOffset inicio, DateTimeOffset fim) =>
        ocupacao.IntegrouDe < ocupacao.IntegrouAte && ocupacao.IntegrouDe <= fim && ocupacao.IntegrouAte > inicio;

    private static DateTimeOffset Maior(DateTimeOffset um, DateTimeOffset outro) => um > outro ? um : outro;

    private static DateTimeOffset Menor(DateTimeOffset um, DateTimeOffset outro) => um < outro ? um : outro;

    /// <summary>
    /// Quantos titulares faltam designar para completar a banca. O titular substituído continua designado e não conta como falta.
    /// </summary>
    internal int TitularesQueFaltam(int integrantes) => Math.Max(0, integrantes - TitularesVigentes.Count());

    private IEnumerable<DesignacaoNaBanca> TitularesVigentes => _vigentes.Where(EhTitular);

    private static IEnumerable<SubstituicaoNaBanca> SubstituicoesDaPresidenciaPeloVice(ComposicaoDaBanca composicao)
    {
        Dictionary<Guid, FuncaoNaBanca> funcoes = composicao.Designacoes.ToDictionary(d => d.Id, d => d.FuncaoNaBanca);
        return composicao.Substituicoes.Where(s => funcoes.GetValueOrDefault(s.DesignacaoSubstituidaId) == FuncaoNaBanca.Presidencia
            && funcoes.GetValueOrDefault(s.DesignacaoSubstitutaId) == FuncaoNaBanca.VicePresidencia);
    }

    private DesignacaoNaBanca? QuemExerceAPresidencia()
    {
        DesignacaoNaBanca? presidencia = TitularesVigentes.SingleOrDefault(EhPresidencia);
        if (presidencia is null || SubstituicaoDe(presidencia) is not { } substituicao) { return presidencia; }
        DesignacaoNaBanca? substituta = DesignacaoSubstituta(substituicao);
        return substituta?.FuncaoNaBanca == FuncaoNaBanca.VicePresidencia ? substituta : null;
    }

    private IEnumerable<(PessoaDaBanca Pessoa, LugarDeVoto Lugar)> VotoPeloLugarDe(DesignacaoNaBanca titular)
    {
        if (QuemVotaPeloLugarDe(titular) is { } quemVota)
        {
            FuncaoNaBanca funcao = EhPresidencia(titular) && quemVota != titular ? FuncaoNaBanca.Integrante : titular.FuncaoNaBanca;
            yield return (quemVota.Pessoa, new(_lugarPorDesignacao[titular.Id], quemVota.Id, funcao));
        }
    }

    private DesignacaoNaBanca? QuemVotaPeloLugarDe(DesignacaoNaBanca titular)
    {
        // O vice que exerce a presidência vota pelo próprio lugar, e o suplente registrado para substituí-lo, pelo da presidência.
        if (titular == _quemExerceAPresidencia || SubstituicaoDe(titular) is not { } substituicao) { return titular; }
        if (!EhPresidencia(titular)) { return DesignacaoSubstituta(substituicao); }
        return _quemExerceAPresidencia is { } vice && SubstituicaoDe(vice) is { } doVice ? DesignacaoSubstituta(doVice) : null;
    }

    private SubstituicaoNaBanca? SubstituicaoDe(DesignacaoNaBanca titular) =>
        _substituicoesEmCurso.Find(s => s.DesignacaoSubstituidaId == titular.Id);

    private DesignacaoNaBanca? DesignacaoSubstituta(SubstituicaoNaBanca substituicao) =>
        _vigentes.Find(d => d.Id == substituicao.DesignacaoSubstitutaId);

    /// <summary>
    /// Liga cada designação de titular ao lugar dela. A que começa a valer ocupa o lugar da mais antiga de mesma função já
    /// encerrada naquele momento e ainda sem sucessora. Se não houver, vice e integrante sucedem um ao outro, para que a troca
    /// não abra um lugar a mais na banca; sem nenhuma a suceder, abre um lugar novo.
    /// </summary>
    private static Dictionary<Guid, Guid> IdentificarLugares(IEnumerable<DesignacaoNaBanca> designacoes)
    {
        Dictionary<Guid, Guid> lugares = [];
        List<DesignacaoNaBanca> semSucessora = [];
        foreach (DesignacaoNaBanca nova in NaOrdemEmQueValeram(designacoes))
        {
            DesignacaoNaBanca? anterior = AnteriorNoLugar(semSucessora, nova);
            lugares[nova.Id] = anterior is null ? nova.Id : lugares[anterior.Id];
            if (anterior is not null) { semSucessora.Remove(anterior); }
            semSucessora.Add(nova);
        }

        return lugares;
    }

    private static DesignacaoNaBanca? AnteriorNoLugar(List<DesignacaoNaBanca> semSucessora, DesignacaoNaBanca nova)
    {
        List<DesignacaoNaBanca> encerradas = semSucessora.FindAll(d => FimDaValidade(d) <= InicioDaValidade(nova));
        return encerradas.Find(d => d.FuncaoNaBanca == nova.FuncaoNaBanca)
            ?? encerradas.Find(d => !EhPresidencia(d) && !EhPresidencia(nova));
    }

    // A ordem é a do início da validade, e não a do registro, para que designar ou revogar depois não mude um lugar já ocupado.
    private static IEnumerable<DesignacaoNaBanca> NaOrdemEmQueValeram(IEnumerable<DesignacaoNaBanca> designacoes) =>
        designacoes.Where(d => EhTitular(d) && d.FoiDesignada && InicioDaValidade(d) < FimDaValidade(d))
            .OrderBy(InicioDaValidade).ThenBy(d => d.DesignadaEm).ThenBy(d => d.Id);

    private static bool EhPresidencia(DesignacaoNaBanca designacao) => designacao.FuncaoNaBanca == FuncaoNaBanca.Presidencia;

    private static bool EhTitular(DesignacaoNaBanca designacao) => designacao.Titularidade == TitularidadeNaBanca.Titular;

    private static DateTimeOffset InicioDaValidade(DesignacaoNaBanca designacao) =>
        designacao.DesignadaEm is { } designadaEm && designadaEm > designacao.VigenteDe ? designadaEm : designacao.VigenteDe;

    private static DateTimeOffset FimDaValidade(DesignacaoNaBanca designacao)
    {
        DateTimeOffset fimDaVigencia = designacao.VigenteAte ?? DateTimeOffset.MaxValue;
        return designacao.RevogadaEm is { } revogadaEm && revogadaEm < fimDaVigencia ? revogadaEm : fimDaVigencia;
    }
}
