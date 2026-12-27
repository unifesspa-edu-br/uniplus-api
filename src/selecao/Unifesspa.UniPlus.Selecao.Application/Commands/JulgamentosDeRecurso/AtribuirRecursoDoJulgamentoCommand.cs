namespace Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

/// <summary>Onde uma só pessoa decide, quem conduz a banca passa o recurso a uma pessoa designada, ou a si.</summary>
/// <param name="Alvo">O julgamento e o ato em que o acesso foi decidido.</param>
/// <param name="DesignacaoId">A designação de quem recebe o recurso.</param>
/// <param name="AtribuicaoVistaId">A atribuição que a pessoa viu ao pedir; nula quando viu o recurso livre.</param>
/// <param name="Justificativa">O texto em claro, como foi enviado.</param>
public sealed record AtribuirRecursoDoJulgamentoCommand(
    AlvoDoAtoNoJulgamento Alvo, Guid? DesignacaoId, Guid? AtribuicaoVistaId, string? Justificativa)
    : ICommand<Result<ReciboDaAtribuicaoDoRecursoDto>>
{
    // A justificativa é dado protegido: a impressão padrão do registro a levaria aos logs.
    public override string ToString() => nameof(AtribuirRecursoDoJulgamentoCommand);
}
