namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record AtualizarEmailInstitucionalDaPessoaCommand(
    Guid ProcessoId, Guid PortariaId, Guid PessoaId, string? Cpf) : ICommand<Result>
{
    public override string ToString() =>
        $"{nameof(AtualizarEmailInstitucionalDaPessoaCommand)} {{ ProcessoId = {ProcessoId}, PortariaId = {PortariaId}, PessoaId = {PessoaId} }}";
}
