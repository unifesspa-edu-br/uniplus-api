namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// O documento que a pessoa vai enviar no recurso: a exigência, do formulário do recurso ou de um documento não aceito, o tipo de
/// mídia (<c>application/pdf</c>, <c>image/jpeg</c> ou <c>image/png</c>) e o tamanho. O nome do arquivo não vai: a API não o guarda.
/// </summary>
public sealed record IniciarEnvioDeDocumentoDoRecursoRequest(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422). É o exigenciaId de documentosAceitos ou de documentosNaoAceitos no formulário do recurso.")]
    Guid? ExigenciaId,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? TipoDeMidia,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422). Zero ou acima do limite da exigência é recusado pela faixa.")]
    long? TamanhoBytes,
    [property: Description("A pessoa da família, como vem em documentosNaoAceitos, sem alterar; nulo quando o documento não é pedido por pessoa da família.")]
    string? OcorrenciaId = null);
