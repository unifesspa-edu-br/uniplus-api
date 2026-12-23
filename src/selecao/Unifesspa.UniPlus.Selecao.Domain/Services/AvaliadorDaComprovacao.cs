namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Decide se a exigência da regra de documento está cumprida, na ocorrência do grupo do formulário quando a regra se repete.
/// Não é consultada para a exigência que não se aplica; <paramref name="aplicavel"/> é indeterminado enquanto falta dado para saber se ela se aplica.
/// </summary>
internal delegate bool ExigenciaCumprida(RegraDeComprovacao regra, string? ocorrenciaId, Ternario aplicavel);

/// <summary>Avalia as regras de comprovação e suas consequências para um candidato.</summary>
public sealed class AvaliadorDaComprovacao
{
    private readonly IReadOnlyDictionary<string, DadoResolvido> _dados;
    private readonly ExigenciaCumprida _cumprida;
    private readonly IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDoGrupo>> _ocorrenciasPorGrupo;
    private readonly IReadOnlySet<Guid> _exigenciasQueAguardamDados;
    private readonly string? _ocorrenciaId;
    private readonly Dictionary<Guid, SituacaoDaComprovacao> _situacoesPorRegra = [];
    private readonly Dictionary<Guid, StatusResolucaoExigencia> _situacoesPorExigencia = [];
    private readonly Dictionary<Guid, List<OcorrenciaAvaliada>> _resolvidas = [];
    private readonly HashSet<Guid> _regrasComConsequenciaAdiada = [];
    private readonly List<RegraNaoAtendida> _regrasNaoAtendidas = [];
    private readonly List<PendenciaDeOrientacao> _pendencias = [];

    private AvaliadorDaComprovacao(
        IReadOnlyDictionary<string, DadoResolvido> dados,
        ExigenciaCumprida cumprida,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDoGrupo>> ocorrencias, IReadOnlySet<Guid> exigenciasQueAguardamDados, string? ocorrenciaId = null)
    {
        _dados = dados;
        _cumprida = cumprida;
        _ocorrenciasPorGrupo = ocorrencias;
        _exigenciasQueAguardamDados = exigenciasQueAguardamDados;
        _ocorrenciaId = ocorrenciaId;
    }

    /// <summary>Avalia pelo que foi enviado: a exigência está cumprida quando se aplica com certeza e as apresentações alcançam a quantidade e a distinção pedidas.</summary>
    public static Result<ResultadoDaComprovacao> Resolver(
        RegrasDeComprovacaoDaVersao regras, IReadOnlyDictionary<string, DadoResolvido> dadosResolvidos,
        IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> apresentacoesPorExigenciaId,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDoGrupo>>? ocorrenciasPorGrupo = null, IReadOnlySet<Guid>? exigenciasQueAguardamDados = null)
    {
        ArgumentNullException.ThrowIfNull(apresentacoesPorExigenciaId);
        return Resolver(regras, dadosResolvidos,
            (regra, ocorrenciaId, aplicavel) => aplicavel == Ternario.Verdadeiro
                && CumpridaPeloEnvio(regra, apresentacoesPorExigenciaId.GetValueOrDefault(regra.DocumentoExigido!.Id, []), ocorrenciaId),
            ocorrenciasPorGrupo, exigenciasQueAguardamDados);
    }

    /// <summary>Avalia pelo critério de quem chama. A quantidade e a distinção das apresentações não são conferidas de novo.</summary>
    internal static Result<ResultadoDaComprovacao> Resolver(
        RegrasDeComprovacaoDaVersao regras, IReadOnlyDictionary<string, DadoResolvido> dadosResolvidos, ExigenciaCumprida cumprida,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDoGrupo>>? ocorrenciasPorGrupo = null, IReadOnlySet<Guid>? exigenciasQueAguardamDados = null)
    {
        ArgumentNullException.ThrowIfNull(regras);
        ArgumentNullException.ThrowIfNull(dadosResolvidos);
        ArgumentNullException.ThrowIfNull(cumprida);
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDoGrupo>> ocorrencias = ocorrenciasPorGrupo
            ?? new Dictionary<string, IReadOnlyList<OcorrenciaDoGrupo>>(StringComparer.Ordinal);
        DomainError? recusa = RecusaDasRegras(regras) ?? RecusaDasOcorrencias(ocorrencias);
        return recusa is not null ? Result<ResultadoDaComprovacao>.Failure(recusa)
            : Result<ResultadoDaComprovacao>.Success(new AvaliadorDaComprovacao(
                dadosResolvidos, cumprida, ocorrencias, exigenciasQueAguardamDados ?? new HashSet<Guid>()).Avaliar(regras));
    }

    private static bool CumpridaPeloEnvio(RegraDeComprovacao regra, IReadOnlyList<ApresentacaoDocumento> apresentacoes, string? ocorrenciaId)
    {
        int quantidade = regra.QuantidadeMinima ?? RegraDeComprovacao.QuantidadeMinimaPadrao;
        List<ApresentacaoDocumento> distintas = [.. apresentacoes.Where(a => ocorrenciaId is null || a.OcorrenciaId == ocorrenciaId).DistinctBy(static a => a.Id)];
        return regra.Distincao?.AtendidaPor(distintas, quantidade) ?? distintas.Count >= quantidade;
    }

    private static DomainError? RecusaDasRegras(RegrasDeComprovacaoDaVersao regras)
    {
        List<RegraDeComprovacao> regrasDeDocumento = [.. regras.RegrasSemGrupo.SelectMany(static r => r.EnumerarRegraEItens()).Where(static regra => regra.Forma == FormaDeComprovacao.Documento)];
        return RecusaDasRegrasDeDocumento(regrasDeDocumento) ?? (regras.RegrasSemGrupo.Any(ContemRepeticaoDentroDeRepeticao)
            ? new DomainError("RegraDeComprovacao.RepeticaoDentroDeRepeticao", "Uma regra repetida não pode conter outra regra de repetição.") : null);
    }

    private static DomainError? RecusaDasRegrasDeDocumento(List<RegraDeComprovacao> regrasDeDocumento)
    {
        if (regrasDeDocumento.Any(static regra => regra.DocumentoExigidoId is null || regra.DocumentoExigido is null))
        {
            return new DomainError("AvaliadorDaComprovacao.RegraSemDocumento", "Uma regra de documento não indica a exigência documental.");
        }
        return regrasDeDocumento.Select(static regra => regra.DocumentoExigidoId).Distinct().Count() != regrasDeDocumento.Count
            ? DocumentoReferenciadoMaisDeUmaVez("Uma exigência documental aparece em mais de uma regra de comprovação.") : null;
    }

    private static DomainError DocumentoReferenciadoMaisDeUmaVez(string mensagem) => new("AvaliadorDaComprovacao.DocumentoReferenciadoMaisDeUmaVez", mensagem);

    private static DomainError? RecusaDasOcorrencias(IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDoGrupo>> ocorrenciasPorGrupo)
    {
        foreach (IReadOnlyList<OcorrenciaDoGrupo> ocorrencias in ocorrenciasPorGrupo.Values)
        {
            if (ocorrencias.Any(static i => string.IsNullOrWhiteSpace(i.OcorrenciaId)))
            {
                return new("AvaliadorDaComprovacao.OcorrenciaDoGrupoInvalida", "Uma ocorrência do grupo não tem identificador.");
            }
            if (ocorrencias.Select(static i => i.OcorrenciaId).Distinct(StringComparer.Ordinal).Count() != ocorrencias.Count)
            {
                return new("AvaliadorDaComprovacao.OcorrenciaDoGrupoInvalida", "Duas ou mais ocorrências do grupo têm o mesmo identificador.");
            }
        }
        return null;
    }

    private ResultadoDaComprovacao Avaliar(RegrasDeComprovacaoDaVersao regras)
    {
        foreach (RegraDeComprovacao regraSemGrupo in regras.RegrasSemGrupo)
        {
            SituacaoDaComprovacao situacao = ResolverRegra(regraSemGrupo);
            IdentificarConsequenciasQueAguardamDados(regraSemGrupo, _situacoesPorRegra, _exigenciasQueAguardamDados, _regrasComConsequenciaAdiada);
            RegistrarRegrasNaoAtendidas(regraSemGrupo, situacao);
        }
        return new(_situacoesPorRegra, _situacoesPorExigencia, ConsequenciasVigentes(), _pendencias, SituacoesDeExigenciaPorOcorrencia(), SituacoesDeRegraPorOcorrencia(), _regrasComConsequenciaAdiada)
        {
            RegrasNaoAtendidas = _regrasNaoAtendidas,
        };
    }

    private List<ConsequenciaAplicavel> ConsequenciasVigentes() => [.. _regrasNaoAtendidas.Select(ConsequenciaDa).OfType<ConsequenciaAplicavel>()];

    private static ConsequenciaAplicavel? ConsequenciaDa(RegraNaoAtendida naoAtendida)
    {
        RegraDeComprovacao regra = naoAtendida.Regra;
        ConsequenciaDoDescumprimento? declarada = regra.Forma == FormaDeComprovacao.Documento ? regra.DocumentoExigido!.ConsequenciaDoDescumprimento : regra.ConsequenciaDoDescumprimento;
        return declarada is { } consequencia && consequencia.MudaOResultado() ? new(regra.Id, regra.Forma, consequencia.Codigo(), naoAtendida.OcorrenciaId) : null;
    }

    private List<SituacaoDaExigenciaPorOcorrencia> SituacoesDeExigenciaPorOcorrencia() => [.. _resolvidas.Values.SelectMany(static r => r)
        .SelectMany(static i => i.SituacoesDasExigencias.Select(par => new SituacaoDaExigenciaPorOcorrencia(par.Key, i.OcorrenciaId, par.Value)))];

    private List<SituacaoDaRegraPorOcorrencia> SituacoesDeRegraPorOcorrencia() => [.. _resolvidas.Values.SelectMany(static r => r)
        .SelectMany(static i => i.SituacoesDasRegras.Select(par => new SituacaoDaRegraPorOcorrencia(par.Key, i.OcorrenciaId, par.Value)))];

    private SituacaoDaComprovacao ResolverRegra(RegraDeComprovacao regra)
    {
        SituacaoDaComprovacao situacao = regra.GrupoDoFormularioParaRepeticao is { } grupo ? ResolverRegraRepetida(regra, grupo) : ResolverRegraSemRepeticao(regra);
        _situacoesPorRegra[regra.Id] = situacao;
        return situacao;
    }

    private SituacaoDaComprovacao ResolverRegraSemRepeticao(RegraDeComprovacao regra) => regra.Forma == FormaDeComprovacao.Documento ? ResolverRegraDeDocumento(regra) : ResolverGrupo(regra);

    private SituacaoDaComprovacao ResolverRegraRepetida(RegraDeComprovacao regra, string grupo)
    {
        List<OcorrenciaAvaliada> resolvidas = [.. _ocorrenciasPorGrupo.GetValueOrDefault(grupo, []).Select(i => AvaliarOcorrencia(regra, i))];
        _resolvidas[regra.Id] = resolvidas;
        return ResolverTodosOsItens([.. resolvidas.Select(static r => r.Situacao)]);
    }

    private OcorrenciaAvaliada AvaliarOcorrencia(RegraDeComprovacao regra, OcorrenciaDoGrupo ocorrencia)
    {
        AvaliadorDaComprovacao resolvedor = new(MesclarDadosDaOcorrencia(_dados, ocorrencia.Atributos), _cumprida, _ocorrenciasPorGrupo, _exigenciasQueAguardamDados, ocorrencia.OcorrenciaId);
        SituacaoDaComprovacao situacao = resolvedor.ResolverRegraSemRepeticao(regra);
        resolvedor._situacoesPorRegra[regra.Id] = situacao;
        IdentificarConsequenciasQueAguardamDados(regra, resolvedor._situacoesPorRegra, _exigenciasQueAguardamDados, resolvedor._regrasComConsequenciaAdiada, naOcorrencia: true);
        return new(ocorrencia.OcorrenciaId, situacao, resolvedor._situacoesPorRegra, resolvedor._situacoesPorExigencia, resolvedor._regrasComConsequenciaAdiada);
    }

    private static Dictionary<string, DadoResolvido> MesclarDadosDaOcorrencia(
        IReadOnlyDictionary<string, DadoResolvido> dados, IReadOnlyDictionary<string, DadoResolvido> atributos)
    {
        Dictionary<string, DadoResolvido> mesclados = new(dados, StringComparer.Ordinal);
        foreach (KeyValuePair<string, DadoResolvido> atributo in atributos)
        {
            mesclados[atributo.Key] = atributo.Value;
        }
        return mesclados;
    }

    private SituacaoDaComprovacao ResolverRegraDeDocumento(RegraDeComprovacao regra)
    {
        DocumentoExigido documento = regra.DocumentoExigido!;
        Ternario aplicavel = _exigenciasQueAguardamDados.Contains(documento.Id) ? Ternario.Indeterminado : documento.AplicavelPara(_dados);
        (_situacoesPorExigencia[documento.Id], SituacaoDaComprovacao situacao) = SituacaoDoDocumento(regra, aplicavel);
        return situacao;
    }

    private (StatusResolucaoExigencia DaExigencia, SituacaoDaComprovacao DaRegra) SituacaoDoDocumento(RegraDeComprovacao regra, Ternario aplicavel)
    {
        if (aplicavel == Ternario.Falso)
        {
            return (StatusResolucaoExigencia.NaoExigida, SituacaoDaComprovacao.NaoExigida);
        }
        if (_cumprida(regra, _ocorrenciaId, aplicavel))
        {
            return (StatusResolucaoExigencia.Cumprida, SituacaoDaComprovacao.Cumprida);
        }
        return aplicavel == Ternario.Indeterminado ? (StatusResolucaoExigencia.AguardandoDados, SituacaoDaComprovacao.AguardandoDados)
            : (StatusResolucaoExigencia.PendenteDeComprovacao, SituacaoDaComprovacao.PendenteDeComprovacao);
    }

    private SituacaoDaComprovacao ResolverGrupo(RegraDeComprovacao regra)
    {
        List<SituacaoDaComprovacao> itens = [.. regra.Itens.Select(ResolverRegra)];
        return regra.Forma == FormaDeComprovacao.TodosOsItens ? ResolverTodosOsItens(itens) : ResolverQuantidadeMinima(itens, regra.QuantidadeMinima ?? RegraDeComprovacao.QuantidadeMinimaPadrao);
    }

    private static SituacaoDaComprovacao ResolverTodosOsItens(IReadOnlyList<SituacaoDaComprovacao> itens)
    {
        List<SituacaoDaComprovacao> restantes = [.. itens.Where(static e => e != SituacaoDaComprovacao.NaoExigida)];
        if (restantes.Count == 0)
        {
            return SituacaoDaComprovacao.NaoExigida;
        }
        if (restantes.Contains(SituacaoDaComprovacao.SemPossibilidadeDeCumprimento))
        {
            return SituacaoDaComprovacao.SemPossibilidadeDeCumprimento;
        }
        if (restantes.All(static e => e == SituacaoDaComprovacao.Cumprida))
        {
            return SituacaoDaComprovacao.Cumprida;
        }
        return restantes.Contains(SituacaoDaComprovacao.PendenteDeComprovacao) ? SituacaoDaComprovacao.PendenteDeComprovacao : SituacaoDaComprovacao.AguardandoDados;
    }

    private static SituacaoDaComprovacao ResolverQuantidadeMinima(IReadOnlyList<SituacaoDaComprovacao> itens, int quantidadeMinima)
    {
        if (itens.All(static e => e == SituacaoDaComprovacao.NaoExigida))
        {
            return SituacaoDaComprovacao.NaoExigida;
        }
        int cumpridos = itens.Count(static e => e == SituacaoDaComprovacao.Cumprida);
        if (cumpridos >= quantidadeMinima)
        {
            return SituacaoDaComprovacao.Cumprida;
        }
        int pendentes = itens.Count(static e => e == SituacaoDaComprovacao.PendenteDeComprovacao);
        int aguardandoDados = itens.Count(static e => e == SituacaoDaComprovacao.AguardandoDados);
        return cumpridos + pendentes + aguardandoDados < quantidadeMinima ? SituacaoDaComprovacao.SemPossibilidadeDeCumprimento
            : aguardandoDados > 0 ? SituacaoDaComprovacao.AguardandoDados : SituacaoDaComprovacao.PendenteDeComprovacao;
    }

    private static bool IdentificarConsequenciasQueAguardamDados(RegraDeComprovacao regra, IReadOnlyDictionary<Guid, SituacaoDaComprovacao> situacoesPorRegra,
        IReadOnlySet<Guid> exigenciasQueAguardamDados, HashSet<Guid> regrasComConsequenciaAdiada, bool naOcorrencia = false)
    {
        if (regra.GrupoDoFormularioParaRepeticao is not null && !naOcorrencia)
        {
            return false;
        }
        SituacaoDaComprovacao situacao = situacoesPorRegra[regra.Id];
        bool aguardaDados = regra.Forma == FormaDeComprovacao.Documento ? RequerAvaliacaoDeConsequencia(situacao) && exigenciasQueAguardamDados.Contains(regra.DocumentoExigido!.Id)
            : GrupoAguardaDadosParaConsequencia(regra, situacoesPorRegra, exigenciasQueAguardamDados, regrasComConsequenciaAdiada, naOcorrencia);
        if (aguardaDados)
        {
            regrasComConsequenciaAdiada.Add(regra.Id);
        }
        return aguardaDados;
    }

    private static bool GrupoAguardaDadosParaConsequencia(RegraDeComprovacao regra, IReadOnlyDictionary<Guid, SituacaoDaComprovacao> situacoesPorRegra,
        IReadOnlySet<Guid> exigenciasQueAguardamDados, HashSet<Guid> regrasComConsequenciaAdiada, bool naOcorrencia)
    {
        List<bool> decisivos = [];
        foreach (RegraDeComprovacao item in regra.Itens)
        {
            bool aguardaDados = IdentificarConsequenciasQueAguardamDados(item, situacoesPorRegra, exigenciasQueAguardamDados, regrasComConsequenciaAdiada, naOcorrencia);
            if (RequerAvaliacaoDeConsequencia(situacoesPorRegra[item.Id]))
            {
                decisivos.Add(aguardaDados);
            }
        }
        return situacoesPorRegra[regra.Id] is SituacaoDaComprovacao.PendenteDeComprovacao or SituacaoDaComprovacao.AguardandoDados && decisivos.Count > 0 && decisivos.All(static b => b);
    }

    private void RegistrarRegrasNaoAtendidas(RegraDeComprovacao regra, SituacaoDaComprovacao situacao)
    {
        if (!RequerAvaliacaoDeConsequencia(situacao) || _regrasComConsequenciaAdiada.Contains(regra.Id))
        {
            return;
        }
        if (regra.GrupoDoFormularioParaRepeticao is not null)
        {
            foreach (OcorrenciaAvaliada ocorrencia in _resolvidas.GetValueOrDefault(regra.Id, []))
            {
                RegistrarRegrasNaoAtendidasDaOcorrencia(regra, ocorrencia);
            }
            return;
        }
        RegistrarConformeAForma(regra, _situacoesPorRegra, _regrasComConsequenciaAdiada, ocorrenciaId: null);
    }

    private void RegistrarRegrasNaoAtendidasDaOcorrencia(RegraDeComprovacao regra, OcorrenciaAvaliada ocorrencia)
    {
        if (NaoAtendidaNaOcorrencia(regra, ocorrencia))
        {
            RegistrarConformeAForma(regra, ocorrencia.SituacoesDasRegras, ocorrencia.RegrasComConsequenciaAdiada, ocorrencia.OcorrenciaId);
        }
    }

    private void RegistrarConformeAForma(RegraDeComprovacao regra, IReadOnlyDictionary<Guid, SituacaoDaComprovacao> situacoesPorRegra,
        IReadOnlySet<Guid> regrasComConsequenciaAdiada, string? ocorrenciaId)
    {
        if (regra.Forma == FormaDeComprovacao.TodosOsItens)
        {
            RegistrarItensNaoAtendidos(regra, situacoesPorRegra, regrasComConsequenciaAdiada, ocorrenciaId);
            return;
        }
        _regrasNaoAtendidas.Add(new(regra, situacoesPorRegra[regra.Id], ocorrenciaId, [.. AlternativasNaoAtendidas(regra, situacoesPorRegra, regrasComConsequenciaAdiada).Distinct()]));
        _pendencias.AddRange(ItensNaoAtendidosSemAdiamento(regra, situacoesPorRegra, regrasComConsequenciaAdiada).Select(item => new PendenciaDeOrientacao(item.Id, ocorrenciaId)));
    }

    private IEnumerable<DocumentoExigido> AlternativasNaoAtendidas(RegraDeComprovacao grupo, IReadOnlyDictionary<Guid, SituacaoDaComprovacao> situacoesPorRegra,
        IReadOnlySet<Guid> regrasComConsequenciaAdiada) =>
        ItensNaoAtendidosSemAdiamento(grupo, situacoesPorRegra, regrasComConsequenciaAdiada).SelectMany(item => item.GrupoDoFormularioParaRepeticao is null
            ? DocumentosNaoAtendidos(item, situacoesPorRegra, regrasComConsequenciaAdiada)
            : _resolvidas.GetValueOrDefault(item.Id, []).Where(ocorrencia => NaoAtendidaNaOcorrencia(item, ocorrencia))
                .SelectMany(ocorrencia => DocumentosNaoAtendidos(item, ocorrencia.SituacoesDasRegras, ocorrencia.RegrasComConsequenciaAdiada)));

    private IEnumerable<DocumentoExigido> DocumentosNaoAtendidos(RegraDeComprovacao regraNaoAtendida, IReadOnlyDictionary<Guid, SituacaoDaComprovacao> situacoesPorRegra,
        IReadOnlySet<Guid> regrasComConsequenciaAdiada) => regraNaoAtendida.Forma == FormaDeComprovacao.Documento
        ? [regraNaoAtendida.DocumentoExigido!] : AlternativasNaoAtendidas(regraNaoAtendida, situacoesPorRegra, regrasComConsequenciaAdiada);

    private static bool NaoAtendidaNaOcorrencia(RegraDeComprovacao regra, OcorrenciaAvaliada ocorrencia) =>
        RequerAvaliacaoDeConsequencia(ocorrencia.Situacao) && !ocorrencia.RegrasComConsequenciaAdiada.Contains(regra.Id);

    private void RegistrarItensNaoAtendidos(RegraDeComprovacao regra, IReadOnlyDictionary<Guid, SituacaoDaComprovacao> situacoesPorRegra,
        IReadOnlySet<Guid> regrasComConsequenciaAdiada, string? ocorrenciaId)
    {
        foreach (RegraDeComprovacao item in ItensNaoAtendidosSemAdiamento(regra, situacoesPorRegra, regrasComConsequenciaAdiada))
        {
            if (item.GrupoDoFormularioParaRepeticao is not null)
            {
                RegistrarRegrasNaoAtendidas(item, situacoesPorRegra[item.Id]);
            }
            else
            {
                RegistrarConformeAForma(item, situacoesPorRegra, regrasComConsequenciaAdiada, ocorrenciaId);
            }
        }
    }

    private static IEnumerable<RegraDeComprovacao> ItensNaoAtendidosSemAdiamento(RegraDeComprovacao regra, IReadOnlyDictionary<Guid, SituacaoDaComprovacao> situacoesPorRegra,
        IReadOnlySet<Guid> regrasComConsequenciaAdiada) =>
        regra.Itens.Where(item => RequerAvaliacaoDeConsequencia(situacoesPorRegra[item.Id]) && !regrasComConsequenciaAdiada.Contains(item.Id));

    private static bool RequerAvaliacaoDeConsequencia(SituacaoDaComprovacao situacao) => situacao is SituacaoDaComprovacao.PendenteDeComprovacao or SituacaoDaComprovacao.AguardandoDados or SituacaoDaComprovacao.SemPossibilidadeDeCumprimento;

    private static bool ContemRepeticaoDentroDeRepeticao(RegraDeComprovacao regra) =>
        (regra.GrupoDoFormularioParaRepeticao is not null && regra.Itens.Any(ContemRepeticaoNaRegraOuNosItens)) || regra.Itens.Any(ContemRepeticaoDentroDeRepeticao);

    private static bool ContemRepeticaoNaRegraOuNosItens(RegraDeComprovacao regra) => regra.GrupoDoFormularioParaRepeticao is not null || regra.Itens.Any(ContemRepeticaoNaRegraOuNosItens);

    private sealed record OcorrenciaAvaliada(string OcorrenciaId, SituacaoDaComprovacao Situacao,
        Dictionary<Guid, SituacaoDaComprovacao> SituacoesDasRegras, Dictionary<Guid, StatusResolucaoExigencia> SituacoesDasExigencias, IReadOnlySet<Guid> RegrasComConsequenciaAdiada);
}
