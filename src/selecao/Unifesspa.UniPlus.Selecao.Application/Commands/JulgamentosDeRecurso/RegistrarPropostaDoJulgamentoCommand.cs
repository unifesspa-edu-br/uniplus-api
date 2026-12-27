namespace Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

/// <summary>Registra a proposta que a banca vai votar.</summary>
/// <param name="Alvo">O julgamento e o ato em que o acesso foi decidido.</param>
public sealed record RegistrarPropostaDoJulgamentoCommand(AlvoDoAtoNoJulgamento Alvo) : ICommand<Result<ReciboDaPropostaDoJulgamentoDto>>;
