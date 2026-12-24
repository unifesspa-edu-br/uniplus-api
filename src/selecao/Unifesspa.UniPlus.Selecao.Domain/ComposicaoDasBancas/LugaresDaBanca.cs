namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O lugar por onde uma pessoa vota na banca.</summary>
/// <param name="LugarId">A primeira designação do lugar, que o identifica mesmo depois de outra pessoa ser designada para ele.</param>
/// <param name="DesignacaoDeQuemVotaId">A designação de quem vota: a do titular ou a do suplente que o substitui.</param>
/// <param name="FuncaoDoVoto">
/// A função do lugar. O vice que substitui a presidência vota como vice-presidência, salvo quando vota pelo lugar da presidência.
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
/// substitui a presidência, ele vota só pelo próprio lugar, e ninguém vota pelo da presidência. A única exceção depende dos votos
/// já dados e está em <see cref="ComOsVotosDados"/>.
/// </summary>
public sealed class LugaresDaBanca
{
    private readonly List<DesignacaoNaBanca> _designacoes;
    private readonly List<SubstituicaoNaBanca> _substituicoes;
    private readonly List<DesignacaoNaBanca> _vigentes;
    private readonly List<SubstituicaoNaBanca> _substituicoesEmCurso;
    private readonly List<SubstituicaoNaBanca> _substituicoesDaPresidenciaPeloVice;
    private readonly Dictionary<Guid, Guid> _lugarPorDesignacao;
    private readonly DesignacaoNaBanca? _quemExerceAPresidencia;
    private readonly List<(PessoaDaBanca Pessoa, LugarDeVoto Lugar)> _quemVota;

    private LugaresDaBanca(ComposicaoDaBanca composicao, DateTimeOffset instante)
    {
        BancaId = composicao.BancaId;
        _designacoes = [.. composicao.Designacoes];
        _substituicoes = [.. composicao.Substituicoes];
        _vigentes = [.. _designacoes.Where(d => d.VigenteEm(instante))];
        _substituicoesEmCurso = [.. _substituicoes.Where(SubstituicaoNaBanca.EmCursoNoInstante(instante).Compile())];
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
    /// outra pessoa já votou pelo dele, e continua ali se o voto dele já está nesse lugar. Se a titular volta depois desse voto,
    /// ele vale, e o vice não vota de novo por lugar nenhum.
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
            ? ComOVicePelaPresidencia(vice, lugarDaPresidencia)
            : this;
    }

    // Com a titular de volta, o vice que votou pelo lugar da presidência já deu o voto dele.
    private LugaresDaBanca SemQuemJaVotouPelaPresidencia(IReadOnlyDictionary<Guid, PessoaDaBanca> quemVotouPorLugar, Guid lugarDaPresidencia) =>
        TitularesVigentes.FirstOrDefault(titular => titular.FuncaoNaBanca == FuncaoNaBanca.VicePresidencia
            && VotouPeloLugar(quemVotouPorLugar, lugarDaPresidencia, titular)) is { } vice ? SemOVotoDe(vice) : this;

    private static bool VotouPeloLugar(IReadOnlyDictionary<Guid, PessoaDaBanca> quemVotouPorLugar, Guid lugarId, DesignacaoNaBanca designacao) =>
        quemVotouPorLugar.TryGetValue(lugarId, out PessoaDaBanca? pessoa) && pessoa.EhAMesmaPessoaQue(designacao.Pessoa);

    private LugaresDaBanca ComOVicePelaPresidencia(DesignacaoNaBanca vice, Guid lugarDaPresidencia) => new(this, vice, lugarDaPresidencia,
        [.. QuemVotaSem(vice), (vice.Pessoa, new(lugarDaPresidencia, vice.Id, FuncaoNaBanca.Presidencia))]);

    private LugaresDaBanca SemOVotoDe(DesignacaoNaBanca vice) =>
        new(this, _quemExerceAPresidencia, LugarDeQuemExerceAPresidencia, [.. QuemVotaSem(vice)]);

    private IEnumerable<(PessoaDaBanca Pessoa, LugarDeVoto Lugar)> QuemVotaSem(DesignacaoNaBanca designacao) =>
        _quemVota.Where(voto => voto.Lugar.DesignacaoDeQuemVotaId != designacao.Id);

    /// <summary>O lugar por onde a pessoa vota no instante; nulo quando ela não vota.</summary>
    internal LugarDeVoto? DaPessoa(PessoaDaBanca pessoa)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        return _quemVota.SingleOrDefault(voto => voto.Pessoa.EhAMesmaPessoaQue(pessoa)).Lugar;
    }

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
    /// enquanto ela é substituída, salvo quando o vice vota por ele.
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
                substituicao => substituicao.DesignacaoSubstitutaId, suplente => suplente.Id, OcupacaoDoSuplente);

    private LugarOcupado OcupacaoDoSuplente(SubstituicaoNaBanca substituicao, DesignacaoNaBanca suplente)
    {
        DesignacaoNaBanca substituida = _designacoes.Single(d => d.Id == substituicao.DesignacaoSubstituidaId);
        (DateTimeOffset de, DateTimeOffset ate) = ParteComum(
            (Maior(substituicao.IniciadaEm, substituicao.RegistradaEm), substituicao.EncerradaEm),
            ParteComum((InicioDaValidade(suplente), FimDaValidade(suplente)), (InicioDaValidade(substituida), FimDaValidade(substituida))));
        return new(_lugarPorDesignacao[substituida.Id], suplente.Id, de, ate);
    }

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
            yield return (quemVota.Pessoa, new(_lugarPorDesignacao[titular.Id], quemVota.Id, titular.FuncaoNaBanca));
        }
    }

    private DesignacaoNaBanca? QuemVotaPeloLugarDe(DesignacaoNaBanca titular)
    {
        // O vice que exerce a presidência vota pelo próprio lugar, ainda que haja um suplente registrado para substituí-lo.
        if (titular == _quemExerceAPresidencia || SubstituicaoDe(titular) is not { } substituicao) { return titular; }
        return EhPresidencia(titular) ? null : DesignacaoSubstituta(substituicao);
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
