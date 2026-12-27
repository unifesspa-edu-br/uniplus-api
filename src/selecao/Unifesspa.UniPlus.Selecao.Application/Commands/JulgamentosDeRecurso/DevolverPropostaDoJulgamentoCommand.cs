namespace Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

/// <summary>Devolve a proposta informada, para que se registre outra.</summary>
/// <param name="Alvo">O julgamento e o ato em que o acesso foi decidido.</param>
/// <param name="PropostaId">A proposta que a pessoa leu e devolve.</param>
/// <param name="Justificativa">O texto em claro, como foi enviado.</param>
public sealed record DevolverPropostaDoJulgamentoCommand(AlvoDoAtoNoJulgamento Alvo, Guid PropostaId, string? Justificativa)
    : ICommand<Result<ReciboDaDevolucaoDaPropostaDto>>
{
    // A justificativa é dado protegido: a impressão padrão do registro a levaria aos logs.
    public override string ToString() => nameof(DevolverPropostaDoJulgamentoCommand);
}
