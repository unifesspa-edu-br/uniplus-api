namespace Unifesspa.UniPlus.Selecao.Application.Commands.DecisoesDaHomologacao;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.DecisoesDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

public sealed record DecidirHomologacaoDasInscricoesCommand(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado,
    string? Resultado, Guid MotivoId, IReadOnlyList<Guid>? InscricaoIds, string? TextoComplementar) : ICommand<Result<ReciboDasDecisoesDto>>;
