namespace Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

/// <summary>Encerra a votação da proposta informada e apura o resultado dela.</summary>
/// <param name="Alvo">O julgamento e o ato em que o acesso foi decidido.</param>
/// <param name="PropostaId">A proposta cuja votação se encerra.</param>
public sealed record EncerrarVotacaoDoJulgamentoCommand(AlvoDoAtoNoJulgamento Alvo, Guid PropostaId) : ICommand<Result<ReciboDoEncerramentoDaVotacaoDto>>;
