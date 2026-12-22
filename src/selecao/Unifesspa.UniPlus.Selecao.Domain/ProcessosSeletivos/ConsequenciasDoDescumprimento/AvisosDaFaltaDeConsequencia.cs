namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConsequenciasDoDescumprimento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O documento obrigatório pedido depois da inscrição em que nada acontece a quem não o comprova. A consequência se
/// lê onde o sistema a aplica: na exigência, ou no grupo de quantidade mínima, que decide por todos os itens dele.
/// </summary>
internal static class AvisosDaFaltaDeConsequencia
{
    private const string Orientacao = "Confira o que o edital prevê e declare a consequência.";

    internal static IReadOnlyList<AvisoConformidade> Da(ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma)
    {
        RegraDeComprovacao[] raizes = [.. configuracao.Exigencias.RegrasDeComprovacao.Where(static regra => regra.RegraQueContemId is null)];
        return [.. Percorrer(configuracao, cronograma, raizes, "documentosExigidos.regrasDeComprovacao").Distinct()];
    }

    private static IEnumerable<AvisoConformidade> Percorrer(
        ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma, RegraDeComprovacao[] regras, string lista) =>
        configuracao.Origem.NaOrdemDeOrigem(lista, regras.Length)
            .Where(indice => !CoerenciaDaConsequenciaDoDescumprimento.Recusada(configuracao, $"{lista}[{indice}]"))
            .SelectMany(indice => DaRegra(configuracao, cronograma, regras[indice], $"{lista}[{indice}]"));

    private static IEnumerable<AvisoConformidade> DaRegra(
        ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma, RegraDeComprovacao regra, string caminho) =>
        regra.Forma switch
        {
            FormaDeComprovacao.Documento => DoDocumento(configuracao, cronograma, regra),
            FormaDeComprovacao.QuantidadeMinimaDeItens => DoGrupo(configuracao, cronograma, regra),
            _ => Percorrer(configuracao, cronograma, [.. regra.Itens], $"{caminho}.itens"),
        };

    private static IEnumerable<AvisoConformidade> DoDocumento(
        ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma, RegraDeComprovacao regra) =>
        regra.DocumentoExigido is { ConsequenciaDoDescumprimento: null } exigencia && CobradaDepoisDaInscricao(configuracao, cronograma, exigencia)
            ? [Aviso($"A exigência {CitacaoDaExigencia.No(configuracao, exigencia)} é obrigatória, mas não declara a consequência para quem não a comprova.")]
            : [];

    private static IEnumerable<AvisoConformidade> DoGrupo(
        ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma, RegraDeComprovacao grupo) =>
        grupo.ConsequenciaDoDescumprimento is null && CitacaoDaExigencia.Documentos(grupo).Any(exigencia => CobradaDepoisDaInscricao(configuracao, cronograma, exigencia))
            ? [Aviso($"O grupo dos documentos {CitacaoDaExigencia.DoGrupo(configuracao, grupo)} tem documento obrigatório, mas não declara a consequência para quem não o comprova.")]
            : [];

    // No recurso o documento não é cobrado de quem recorre, e há aviso próprio para o marcado como obrigatório.
    private static bool CobradaDepoisDaInscricao(ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma, DocumentoExigido exigencia) =>
        exigencia.Obrigatorio && !cronograma.ServeAFaseDeInscricao(exigencia.ExigidoNaFaseId)
        && !FormulariosDosRecursos.Indicados(configuracao).Contains(exigencia.FormularioCodigo);

    private static AvisoConformidade Aviso(string situacao) => new(
        CodigosDeAvisoDeConformidade.ExigenciaObrigatoriaSemConsequencia, DimensaoConformidade.ExigenciasDocumentais, $"{situacao} {Orientacao}");
}
