namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Corpo da confirmação: o ETag da resposta do PUT, que fixa a versão do objeto que o verificador confere.</summary>
public sealed record ConfirmarEnvioDeDocumentoDaInscricaoRequest(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? Etag);
