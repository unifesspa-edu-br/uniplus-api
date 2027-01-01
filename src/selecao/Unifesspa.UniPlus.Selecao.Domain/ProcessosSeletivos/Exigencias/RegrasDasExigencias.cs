namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class RegrasDasExigencias
{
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
    /// etapa, o formulário, a repetição, e as datas de referência, nessa ordem de assunto e, em cada um, pela posição da exigência.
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
    // o formulário, a repetição, as datas de referência e a exigência de envio.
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
            .. ConferenciaDaExigenciaDeEnvio.Conferir(VinculoDeEnvio.DaLista(configuracao, documentos, caminhos, regras)),
        ];
    }

    private static IReadOnlyList<FieldError> RecusasDaRepeticaoPorGrupo(
        ConfiguracaoDeclarada configuracao, IReadOnlyList<RegraDeComprovacao> regras, IReadOnlyList<string> caminhosDasRegras) =>
        ConferenciaDaRepeticaoPorGrupo.Conferir(
            ConhecimentoDosDados.Da(configuracao, CatalogoDosDadosCitados.Vazio), RepeticaoDaExigencia.DasRegras(regras, caminhosDasRegras));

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
        ConfiguracaoDeclarada configuracao, IEnumerable<DocumentoExigido> documentos, IReadOnlyList<string> caminhosDasExigencias)
    {
        ExigenciaDeDocumentoDoFormulario[] exigencias = [.. documentos.Select(ExigenciaDeDocumentoDoFormulario.De)];
        HashSet<string> recusados = configuracao.Origem.PartesRecusadas
            .Where(static parte => parte.Caminho == PartesRecusadasDaColeta.ListaDosFormularios && parte.Chave is not null)
            .Select(static parte => parte.Chave!).ToHashSet(StringComparer.Ordinal);
        HashSet<string> caminhosSuspensos = exigencias.Select((exigencia, indice) => (exigencia, indice))
            .Where(item => recusados.Contains(item.exigencia.CodigoDoFormulario.Valor))
            .Select(item => $"{caminhosDasExigencias[item.indice]}.{ConferenciaDasExigenciasDoFormulario.CaminhoDoFormulario}")
            .ToHashSet(StringComparer.Ordinal);
        return [.. ConferenciaDasExigenciasDoFormulario.Conferir(configuracao.Coleta.FormulariosDeclarados, exigencias, caminhosDasExigencias)
            .Where(causa => causa.Error.Code != FormulariosDeclaradosErrorCodes.ExigenciaEmFormularioInexistente || !caminhosSuspensos.Contains(causa.Field!))];
    }

    private static MudancaDaConfiguracao MudancaDaTroca(
        ConfiguracaoDeclarada configuracao, IReadOnlyList<RegraDeComprovacao> todasAsRegras, IReadOnlyList<DocumentoExigido> documentos) => new()
        {
            DocumentosExigidos = Troca.Substituindo(configuracao.Exigencias.DocumentosExigidos, documentos),
            RegrasDeComprovacao = Troca.Substituindo(configuracao.Exigencias.RegrasDeComprovacao, todasAsRegras),
        };

    /// <summary>
    /// O código do grupo repetível pelo qual a regra de documento se repete; nulo quando a exigência não repete.
    /// O gatilho dela cita, além dos dados do candidato, os campos desse grupo. Quando a leitura cortou a regra do
    /// documento por recusar outro da mesma regra, o grupo vem do que as regras enviadas declaram, que a origem guarda.
    /// </summary>
    public static string? GrupoDaRepeticao(ConfiguracaoDeclarada configuracao, Guid documentoExigidoId)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        RegraDeComprovacao? regra = configuracao.Exigencias.RegrasDeComprovacao.FirstOrDefault(n => n.DocumentoExigidoId == documentoExigidoId);
        while (regra is { GrupoDoFormularioParaRepeticao: null, RegraQueContemId: { } paiId })
        {
            regra = configuracao.Exigencias.RegrasDeComprovacao.FirstOrDefault(n => n.Id == paiId);
        }

        return regra?.GrupoDoFormularioParaRepeticao
            ?? (regra is null ? GrupoEnviadoDaRepeticao(configuracao, documentoExigidoId) : null);
    }

    // Sem regra adotada citando o documento, o grupo é o que as regras enviadas declaram para a chave: nulo quando
    // nenhuma regra a cita ou quando a cadeia declarada não tem grupo.
    private static string? GrupoEnviadoDaRepeticao(ConfiguracaoDeclarada configuracao, Guid documentoExigidoId)
    {
        string? chave = configuracao.Exigencias.DocumentosExigidos.FirstOrDefault(n => n.Id == documentoExigidoId)?.Chave.Valor;
        return chave is null ? null : configuracao.Origem.GrupoDeRepeticaoDaChaveEnviada(chave);
    }

    /// <summary>Os dados dos campos do grupo repetível de código dado; vazio quando o processo não o tem.</summary>
    public static IReadOnlySet<string> CamposDoGrupo(ConfiguracaoDeclarada configuracao, string? codigoDoGrupo)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        HashSet<string> campos = new(
                configuracao.Coleta.GruposColetados.Where(g => string.Equals(g.Codigo, codigoDoGrupo, StringComparison.Ordinal))
                    .SelectMany(static g => g.Subitens).Select(static s => s.DadoCodigo),
                StringComparer.Ordinal);
        if (campos.Contains(IdadeDoMembro.Nascimento))
        {
            campos.Add(IdadeDoMembro.Idade);
            campos.Add(IdadeDoMembro.Maioridade);
        }
        return campos;
    }
}
