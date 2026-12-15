namespace Unifesspa.UniPlus.Configuracao.API.Contracts.Requests;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Corpo da transferência: a unidade ativa que passa a manter o cadastro.</summary>
public sealed record TransferirAssinanteRequest(
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)] Guid? UnidadeDeDestinoId);
