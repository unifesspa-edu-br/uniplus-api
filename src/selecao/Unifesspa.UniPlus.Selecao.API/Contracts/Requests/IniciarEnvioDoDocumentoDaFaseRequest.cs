namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;

using Controllers;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Corpo de <see cref="DocumentosDaFaseAPublicarController.IniciarEnvio"/>: o nome com que a pessoa recebe o arquivo no
/// download e o tipo de mídia dele — <c>application/pdf</c>,
/// <c>application/vnd.openxmlformats-officedocument.wordprocessingml.document</c> (DOCX) ou
/// <c>application/vnd.oasis.opendocument.text</c> (ODT). A finalidade não é informada: o arquivo da fase é sempre de ato.
/// </summary>
public sealed record IniciarEnvioDoDocumentoDaFaseRequest(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? NomeArquivo,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? TipoDeMidia);
