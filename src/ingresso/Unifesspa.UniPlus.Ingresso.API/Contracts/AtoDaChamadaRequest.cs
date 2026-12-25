namespace Unifesspa.UniPlus.Ingresso.API.Contracts;

using Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>O ato de convocação publicado com a chamada. O tipo do ato não se informa: é o que o edital prevê na fase.</summary>
/// <param name="DataDoAto">Data que o documento declara.</param>
/// <param name="Assinante">Quem assina o ato, até 200 caracteres.</param>
/// <param name="DocumentoPrincipalId">O PDF do ato, já enviado e confirmado como documento de ato do processo.</param>
/// <param name="Numero">Número que o documento declara, quando tem, até 60 caracteres.</param>
/// <param name="Anexos">Os anexos, na ordem em que o ato os apresenta, até 20. Ausente ou vazio quando não há.</param>
public sealed record AtoDaChamadaRequest(
    [property: ObrigatorioNoContrato] DateOnly? DataDoAto,
    [property: ObrigatorioNoContrato] string? Assinante,
    [property: ObrigatorioNoContrato] Guid? DocumentoPrincipalId,
    string? Numero = null,
    IReadOnlyList<AnexoDoAtoDaChamadaRequest>? Anexos = null)
{
    // O item nulo da lista vira anexo sem documento, que é recusado na posição dele.
    internal AtoInformadoNaChamada ParaComando() => new(
        Numero,
        DataDoAto,
        Assinante,
        DocumentoPrincipalId,
        [.. (Anexos ?? []).Select(static anexo => new AnexoDoAtoDaChamada(anexo?.DocumentoId, anexo?.Nome))]);
}

/// <summary>Um anexo do ato de convocação.</summary>
/// <param name="DocumentoId">O documento já enviado e confirmado como documento de ato do processo.</param>
/// <param name="Nome">Nome do arquivo no download.</param>
public sealed record AnexoDoAtoDaChamadaRequest(
    [property: ObrigatorioNoContrato] Guid? DocumentoId,
    [property: ObrigatorioNoContrato] string? Nome);
