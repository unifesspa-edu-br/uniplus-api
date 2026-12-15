namespace Unifesspa.UniPlus.Configuracao.API.Contracts.Requests;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Corpo da consulta e do aceite do convite. A referência vai no corpo, e nunca na rota, para não entrar nos registros de
/// requisição; referência ausente recebe a mesma resposta de convite indisponível.
/// </summary>
public sealed record ReferenciaDoConviteRequest(
    [property: ObrigatorioNoContrato, Description("Referência recebida no link do convite.")] Guid? Referencia);
