namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class BaseLegalDasExigencias
{
    private const string MensagemDeBaseLegalNaoResolvida = "determina o resultado e não tem base legal resolvida. Informe ao menos uma base legal resolvida.";

    internal static IReadOnlyList<FieldError> Recusas(ConfiguracaoDeclarada configuracao) =>
    [
        .. configuracao.Exigencias.DocumentosExigidos.Select(static (exigencia, posicao) => (exigencia, posicao))
            .Where(static item => item.exigencia.DeterminaResultado() && !item.exigencia.BasesLegaisResolvidas().Any())
            .Select(static item => RecusaDaExigencia(item.exigencia, item.posicao)),
        .. CaminhosDasExigencias.RegrasDaConfiguracao(configuracao)
            .Where(static item => item.Regra.DeterminaResultado() && !item.Regra.BasesLegaisResolvidas().Any())
            .Select(static item => RecusaDaRegra(item.Regra, item.Caminho)),
    ];

    private static FieldError RecusaDaExigencia(DocumentoExigido exigencia, int posicao) =>
        new(CaminhosDasExigencias.DaExigencia(posicao), new DomainError(
            ProcessoSeletivoErrorCodes.ConformidadeInsuficiente,
            $"A exigência do documento {TextoCodigoENome.Descrever(exigencia.TipoDocumentoCodigo, exigencia.TipoDocumentoNome)} {MensagemDeBaseLegalNaoResolvida}"));

    private static FieldError RecusaDaRegra(RegraDeComprovacao regra, string caminho) =>
        new(caminho, new DomainError(ProcessoSeletivoErrorCodes.ConformidadeInsuficiente,
            $"A regra de quantidade mínima de {regra.QuantidadeMinima} itens do grupo {MensagemDeBaseLegalNaoResolvida}"));
}
