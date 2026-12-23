namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Confere as datas do documento (UNI-REQ-0353): a de emissão, quando a exigência tem prazo de emissão, e a de vencimento, quando ela só
/// aceita documento válido. As duas ficam registradas para a chamada seguinte conferir o prazo e a validade; aqui não são comparadas com eles.
/// </summary>
internal static class ConferenciaDasDatasDoItem
{
    /// <param name="decisao">A decisão informada.</param>
    /// <param name="item">O documento decidido; nulo quando não se sabe qual é, e então nenhuma data é cobrada nem recusada.</param>
    /// <param name="campo">O campo da decisão.</param>
    internal static IReadOnlyList<FieldError> Conferir(DecisaoInformada decisao, ItemDaAnalise? item, string campo)
    {
        if (item is null)
        {
            return [];
        }

        bool aceitoComArquivo = item.Apresentado && decisao.ResultadoReconhecido is ResultadoDoItemDoParecer.Aceito;
        return
        [
            .. DaData($"{campo}.dataDeEmissao", decisao.DataDeEmissao, item.PedeDataDeEmissao,
                aceitoComArquivo ? ParecerDaBancaErrors.DataDeEmissaoNaoInformada() : null),
            .. DaData($"{campo}.dataDeVencimento", decisao.DataDeVencimento, item.PedeDataDeVencimento, FaltaDoVencimento(aceitoComArquivo)),
        ];
    }

    // Só aqui se decide se o documento que não traz vencimento pode ser aceito quando a exigência só aceita documento válido: hoje não pode.
    private static DomainError? FaltaDoVencimento(bool aceitoComArquivo) =>
        aceitoComArquivo ? ParecerDaBancaErrors.DataDeVencimentoNaoInformada() : null;

    private static IReadOnlyList<FieldError> DaData(string campo, DateOnly? data, bool pedida, DomainError? recusaDaFalta) => (data, pedida) switch
    {
        (not null, false) => [new(campo, ParecerDaBancaErrors.DataNaoExigida())],
        (null, true) when recusaDaFalta is not null => [new(campo, recusaDaFalta)],
        _ => [],
    };
}
