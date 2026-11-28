namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Corpo de <c>POST .../inscricao/documentos/envios</c>: a exigência da configuração congelada da versão da
/// inscrição, a ocorrência quando ela se repete por ocorrência de um grupo, a apresentação a que o
/// arquivo se junta (o verso depois da frente), o tipo de mídia (<c>application/pdf</c>,
/// <c>image/jpeg</c> ou <c>image/png</c>) e o tamanho que o cliente vai enviar. O nome do arquivo não
/// vai: a API não o guarda.
/// </summary>
public sealed record IniciarEnvioDeDocumentoDaInscricaoRequest(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    Guid? ExigenciaId,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? TipoDeMidia,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422). Zero ou acima do limite da exigência é recusado pela faixa.")]
    long? TamanhoBytes,
    string? OcorrenciaId = null,
    Guid? ApresentacaoId = null);
