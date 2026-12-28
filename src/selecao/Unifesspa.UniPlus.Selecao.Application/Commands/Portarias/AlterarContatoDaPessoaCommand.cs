namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record AlterarContatoDaPessoaCommand(
    Guid ProcessoId, Guid PortariaId, Guid PessoaId, string? Telefone, string? Email) : ICommand<Result>
{
    public override string ToString() =>
        $"{nameof(AlterarContatoDaPessoaCommand)} {{ ProcessoId = {ProcessoId}, PortariaId = {PortariaId}, PessoaId = {PessoaId} }}";
}
