namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Recusa o aceite do documento obrigatório que não foi apresentado: não há o que aceitar, e o cadastro seria deferido sem ele. O documento
/// aproveitado de outra exigência conta como apresentado.
/// </summary>
internal static class ConferenciaDoAceiteSemDocumento
{
    private const string Lista = "itens";

    internal static IEnumerable<FieldError> Conferir(IReadOnlyList<DecisaoInformada> decisoes, ItensDaAnalise analise)
    {
        HashSet<Guid> semDocumento = [.. analise.ADecidir.Where(item => ObrigatorioSemDocumento(item, analise.Comprovacao)).Select(static item => item.ItemId)];

        return decisoes.Select(static (decisao, posicao) => (decisao, posicao))
            .Where(static informada => informada.decisao.ResultadoReconhecido is ResultadoDoItemDoParecer.Aceito)
            .Where(informada => informada.decisao.ItemId is { } itemId && semDocumento.Contains(itemId))
            .Select(static informada => Recusa(informada.decisao.ItemId!.Value, informada.posicao));
    }

    // Com algum arquivo, há o que analisar, e a banca decide mesmo que falte parte da quantidade pedida.
    private static bool ObrigatorioSemDocumento(ItemDaAnalise item, ComprovacaoDoCadastro comprovacao) =>
        !item.Apresentado
        && comprovacao.RegraDa(item.ExigenciaId) is { DocumentoExigido.Obrigatorio: true } regra
        && !comprovacao.Apresentada(regra, item.OcorrenciaId);

    private static FieldError Recusa(Guid itemId, int posicao) => new($"{Lista}[{posicao}].resultado", ParecerDaBancaErrors.AceiteSemDocumento(),
        Identificadores: [new(Lista, itemId.ToString("D", CultureInfo.InvariantCulture))]);
}
