namespace Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

/// <summary>Registra o voto de quem faz o pedido na proposta informada.</summary>
/// <param name="Alvo">O julgamento e o ato em que o acesso foi decidido.</param>
/// <param name="PropostaId">A proposta que a pessoa leu e em que vota.</param>
/// <param name="Sentido">O código do sentido do voto, como foi enviado.</param>
public sealed record VotarNoJulgamentoCommand(AlvoDoAtoNoJulgamento Alvo, Guid PropostaId, string? Sentido) : ICommand<Result<ReciboDoVotoDto>>;
