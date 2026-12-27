namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Voto na proposta de um julgamento de recurso.</summary>
public sealed record VotarNoJulgamentoRequest([property: ObrigatorioNoContrato, AceitaCodigosDe<SentidoDoMotivo>] string? Sentido);
