namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O lugar por onde uma pessoa vota na banca.</summary>
/// <param name="LugarId">A primeira designação do lugar, que o identifica mesmo depois de outra pessoa ser designada para ele.</param>
/// <param name="DesignacaoDeQuemVotaId">A designação de quem vota: a do titular ou a do suplente que o substitui.</param>
/// <param name="FuncaoDoVoto">A função do lugar. O vice vota como vice-presidência, mesmo quando substitui a presidência.</param>
public sealed record LugarDeVoto(Guid LugarId, Guid DesignacaoDeQuemVotaId, FuncaoNaBanca FuncaoDoVoto);

/// <summary>
/// Os lugares dos titulares da banca num instante e quem vota por eles (UNI-REQ-0276 e UNI-REQ-0648). Enquanto o vice
/// substitui a presidência, ele vota só pelo próprio lugar, e ninguém vota pelo da presidência.
/// </summary>
internal sealed class LugaresDaBanca
{
    private readonly List<DesignacaoNaBanca> _vigentes;
    private readonly List<SubstituicaoNaBanca> _substituicoesEmCurso;
    private readonly Dictionary<Guid, Guid> _lugarPorDesignacao;
    private readonly DesignacaoNaBanca? _quemExerceAPresidencia;
    private readonly List<(PessoaDaBanca Pessoa, LugarDeVoto Lugar)> _quemVota;

    private LugaresDaBanca(ComposicaoDaBanca composicao, DateTimeOffset instante)
    {
        _vigentes = [.. composicao.Designacoes.Where(d => d.VigenteEm(instante))];
        _substituicoesEmCurso = [.. composicao.Substituicoes.Where(SubstituicaoNaBanca.EmCursoNoInstante(instante).Compile())];
        _lugarPorDesignacao = IdentificarLugares(composicao.Designacoes);
        _quemExerceAPresidencia = QuemExerceAPresidencia();
        _quemVota = [.. TitularesVigentes.SelectMany(VotoPeloLugarDe)];
        QuePodemVotar = _quemVota.Select(voto => voto.Lugar.LugarId).ToHashSet();
    }

    internal static LugaresDaBanca Em(ComposicaoDaBanca composicao, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(composicao);
        return new(composicao, instante);
    }

    /// <summary>O lugar por onde a pessoa vota no instante; nulo quando ela não vota.</summary>
    internal LugarDeVoto? DaPessoa(PessoaDaBanca pessoa)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        return _quemVota.SingleOrDefault(voto => AtuacaoEmBancaParalela.MesmaPessoa(voto.Pessoa, pessoa)).Lugar;
    }

    /// <summary>O lugar da presidência titular ou, enquanto ela é substituída, o do vice; nulo quando ninguém a exerce.</summary>
    internal Guid? LugarDeQuemExerceAPresidencia =>
        _quemExerceAPresidencia is { } designacao ? _lugarPorDesignacao[designacao.Id] : null;

    /// <summary>Os lugares que têm quem vote por eles no instante. O da presidência fica fora enquanto ela é substituída.</summary>
    internal IReadOnlySet<Guid> QuePodemVotar { get; }

    /// <summary>
    /// Quantos titulares faltam designar para completar a banca. O titular substituído continua designado e não conta como falta.
    /// </summary>
    internal int TitularesQueFaltam(int integrantes) => Math.Max(0, integrantes - TitularesVigentes.Count());

    private IEnumerable<DesignacaoNaBanca> TitularesVigentes => _vigentes.Where(EhTitular);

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
