namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Fatos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class RegrasDasExigencias
{
    private const string CampoDoReenvio = "indeferimento.abrePrazoParaReenvio";

    internal static Result<MudancaDaConfiguracao> Planejar(ConfiguracaoDeclarada configuracao, IReadOnlyList<RegraDeComprovacao> regrasSemGrupo)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        IReadOnlyList<FieldError> recusas = RecusasDaDefinicao(
            configuracao, regrasSemGrupo, CaminhosDasExigencias.NaLista(CaminhosDasExigencias.ListaDasRegrasNoPedido, regrasSemGrupo.Count));
        if (recusas.Count > 0)
        {
            return Result<MudancaDaConfiguracao>.ValidationFailure(recusas);
        }

        List<RegraDeComprovacao> todasAsRegras = TodasAsRegras(regrasSemGrupo);
        return Result<MudancaDaConfiguracao>.Success(MudancaDaTroca(configuracao, todasAsRegras, DocumentosDasRegras(todasAsRegras)));
    }

    /// <summary>
    /// Todas as recusas que as regras de comprovação recebidas teriam na configuração, sem alterá-la: o vínculo com a fase e a
    /// etapa, o formulário, a repetição, as datas de referência e o reenvio, nessa ordem de assunto e, em cada um, pela posição da exigência.
    /// <paramref name="caminhosDasRegrasSemGrupo"/> traz o caminho de cada regra sem grupo no pedido, que pode pular posições.
    /// </summary>
    public static IReadOnlyList<FieldError> RecusasDaDefinicao(
        ConfiguracaoDeclarada configuracao, IReadOnlyList<RegraDeComprovacao> regrasSemGrupo, IReadOnlyList<string> caminhosDasRegrasSemGrupo)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(regrasSemGrupo);

        List<RegraDeComprovacao> todasAsRegras = TodasAsRegras(regrasSemGrupo);
        return Recusas(configuracao, todasAsRegras, DocumentosDasRegras(todasAsRegras), CaminhosDasExigencias.DasRegras(regrasSemGrupo, caminhosDasRegrasSemGrupo));
    }

    private static List<RegraDeComprovacao> TodasAsRegras(IReadOnlyList<RegraDeComprovacao> regrasSemGrupo) =>
        [.. regrasSemGrupo.SelectMany(static regra => regra.EnumerarRegraEItens())];

    private static List<DocumentoExigido> DocumentosDasRegras(IReadOnlyList<RegraDeComprovacao> todasAsRegras) =>
        [.. todasAsRegras.Where(static regra => regra.Forma == FormaDeComprovacao.Documento).Select(static regra => regra.DocumentoExigido!)];

    // Cada assunto traz todas as recusas dele e os assuntos saem juntos, na ordem em que orientam: o vínculo com a fase e a etapa,
    // o formulário, a repetição, as datas de referência e o reenvio.
    private static IReadOnlyList<FieldError> Recusas(
        ConfiguracaoDeclarada configuracao, IReadOnlyList<RegraDeComprovacao> regras, IReadOnlyList<DocumentoExigido> documentos, IReadOnlyList<string> caminhosDasRegras)
    {
        IReadOnlyList<string> caminhos = CaminhosDasExigencias.DosDocumentos(regras, caminhosDasRegras);
        IReadOnlyList<FaseCronograma> fases = configuracao.Cronograma.CronogramaFases;
        return
        [
            .. ValidadorVinculoDaExigencia.RecusasDosVinculos(documentos, caminhos, fases, configuracao.Avaliacao.Etapas),
            .. FormularioDasExigenciasNoCronograma(configuracao, documentos, caminhos),
            .. RecusasDaRepeticaoPorGrupo(configuracao, regras, caminhosDasRegras),
            .. DatasDeReferenciaNoCronograma.ConferirConjunto(fases, documentos, [.. caminhos.Select(static caminho => caminho + ".requisitos")]),
            .. RecusasDaPendenciaDeReenvio(configuracao, regras, caminhosDasRegras),
        ];
    }

    private static IReadOnlyList<FieldError> RecusasDaRepeticaoPorGrupo(
        ConfiguracaoDeclarada configuracao, IReadOnlyList<RegraDeComprovacao> regras, IReadOnlyList<string> caminhosDasRegras) =>
        ConferenciaDaRepeticaoPorGrupo.Conferir(
            ConhecimentoDosFatos.Da(configuracao, CatalogoDosFatosCitados.Vazio), RepeticaoDaExigencia.DasRegras(regras, caminhosDasRegras));

    // A exigência de fase fora do cronograma não tem fase para comparar com a do formulário: não recebe recusa de formulário. O que cita formulário que ainda não existe é aceito no rascunho.
    private static IReadOnlyList<FieldError> FormularioDasExigenciasNoCronograma(
        ConfiguracaoDeclarada configuracao, IReadOnlyList<DocumentoExigido> documentos, IReadOnlyList<string> caminhos) =>
        ConferenciaDasExigenciasDoFormulario.ConferirConjunto(
            configuracao.Coleta.FormulariosDeclarados,
            [.. documentos.Select(documento => new ExigenciaDeDocumentoDoFormulario(
                documento.FormularioCodigo, ValidadorVinculoDaExigencia.FaseDaExigencia(documento, configuracao.Cronograma.CronogramaFases)?.Id))],
            caminhos);

    /// <summary>
    /// A exigência cita um formulário que o processo tem, ligado à fase dela (ADR-0171). Todas as recusas saem
    /// juntas, apontando o formulário de cada exigência pelo caminho dela em <paramref name="caminhosDasExigencias"/>.
    /// </summary>
    internal static IReadOnlyList<FieldError> FormularioDasExigencias(
        ConfiguracaoDeclarada configuracao, IEnumerable<DocumentoExigido> documentos, IReadOnlyList<string> caminhosDasExigencias) =>
        ConferenciaDasExigenciasDoFormulario.Conferir(
            configuracao.Coleta.FormulariosDeclarados,
            [.. documentos.Select(ExigenciaDeDocumentoDoFormulario.De)],
            caminhosDasExigencias);

    private static MudancaDaConfiguracao MudancaDaTroca(
        ConfiguracaoDeclarada configuracao, IReadOnlyList<RegraDeComprovacao> todasAsRegras, IReadOnlyList<DocumentoExigido> documentos) => new()
        {
            DocumentosExigidos = Troca.Substituindo(configuracao.Exigencias.DocumentosExigidos, documentos),
            RegrasDeComprovacao = Troca.Substituindo(configuracao.Exigencias.RegrasDeComprovacao, todasAsRegras),
        };

    // Consequência de reenvio exige que a fase permita complementação, para regra de documento e para grupo; o
    // sentido inverso é conferido ao redefinir o cronograma.
    private static IReadOnlyList<FieldError> RecusasDaPendenciaDeReenvio(
        ConfiguracaoDeclarada configuracao, IReadOnlyList<RegraDeComprovacao> regras, IReadOnlyList<string> caminhosDasRegras) =>
        [.. regras.Select((regra, posicao) => RecusaDoReenvio(configuracao, regra, caminhosDasRegras[posicao])).OfType<FieldError>()];

    private static FieldError? RecusaDoReenvio(ConfiguracaoDeclarada configuracao, RegraDeComprovacao regra, string caminho)
    {
        bool ehDocumento = regra.Forma == FormaDeComprovacao.Documento;
        bool abrePrazo = ehDocumento ? regra.DocumentoExigido!.AbrePrazoParaReenvio : regra.AbrePrazoParaReenvio;
        return abrePrazo && regra.FaseComum() is { } faseId && ConferirConsequenciaPendenciaReenvio(configuracao, faseId) is { } erro
            ? new FieldError($"{(ehDocumento ? CaminhosDasExigencias.DoDocumento(caminho) : caminho)}.{CampoDoReenvio}", erro)
            : null;
    }

    /// <summary>
    /// A consequência de reenvio exige uma fase que permita complementação.
    /// </summary>
    internal static DomainError? ConferirConsequenciaPendenciaReenvio(ConfiguracaoDeclarada configuracao, Guid faseId)
    {
        FaseCronograma? fase = configuracao.Cronograma.CronogramaFases.FirstOrDefault(f => f.Id == faseId);
        if (fase is null)
        {
            // A fase fora do cronograma é recusada pelo vínculo da exigência, que sai junto; aqui não há fase para conferir.
            return null;
        }

        return fase.PermiteComplementacao
            ? null
            : new DomainError(
                "DocumentoExigido.PendenciaReenvioExigeComplementacao",
                $"A fase {fase.Citacao} (ordem {fase.Ordem}) não permite complementação — a consequência que abre prazo para reenvio exige que a fase permita complementação.");
    }

    /// <summary>Verifica se uma fase possui consequência de reenvio declarada.</summary>
    internal static bool ExisteConsequenciaPendenciaReenvioNaFase(ConfiguracaoDeclarada configuracao, Guid faseId) =>
        configuracao.Exigencias.DocumentosExigidos.Any(d => d.ExigidoNaFaseId == faseId && d.AbrePrazoParaReenvio)
        || configuracao.Exigencias.RegrasDeComprovacao.Any(n => n.AbrePrazoParaReenvio && n.FaseComum() == faseId);

    /// <summary>
    /// O código do grupo repetível pelo qual a regra de documento se repete; nulo quando a exigência não repete.
    /// O gatilho dela cita, além dos dados do candidato, os campos desse grupo.
    /// </summary>
    public static string? GrupoDaRepeticao(ConfiguracaoDeclarada configuracao, Guid documentoExigidoId)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        RegraDeComprovacao? regra = configuracao.Exigencias.RegrasDeComprovacao.FirstOrDefault(n => n.DocumentoExigidoId == documentoExigidoId);
        while (regra is { GrupoDoFormularioParaRepeticao: null, RegraQueContemId: { } paiId })
        {
            regra = configuracao.Exigencias.RegrasDeComprovacao.FirstOrDefault(n => n.Id == paiId);
        }

        return regra?.GrupoDoFormularioParaRepeticao;
    }

    /// <summary>Os fatos dos campos do grupo repetível de código dado; vazio quando o processo não o tem.</summary>
    public static IReadOnlySet<string> CamposDoGrupo(ConfiguracaoDeclarada configuracao, string? codigoDoGrupo)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return new HashSet<string>(
                configuracao.Coleta.GruposColetados.Where(g => string.Equals(g.Codigo, codigoDoGrupo, StringComparison.Ordinal))
                    .SelectMany(static g => g.Subitens).Select(static s => s.FatoCodigo),
                StringComparer.Ordinal);
    }
}
