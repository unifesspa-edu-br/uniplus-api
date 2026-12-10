namespace Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere o rascunho sob a trava e o cadastra como processo.</summary>
public static class CadastrarProcessoDoRascunhoCommandHandler
{
    public static async Task<Result> Handle(CadastrarProcessoDoRascunhoCommand command,
        BloqueioDoRascunhoDeProcessoSeletivo bloqueio, LeituraDoInstanteDoComando instantes,
        CadastroDoProcessoDoRascunho cadastro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(bloqueio);
        ArgumentNullException.ThrowIfNull(instantes);
        ArgumentNullException.ThrowIfNull(cadastro);
        Result<RascunhoDeProcessoSeletivo> rascunho = await bloqueio
            .BloquearEConferirAsync(command.Id, command.Precondicao, cancellationToken).ConfigureAwait(false);
        if (rascunho.IsFailure) return Result.ValidationFailure(rascunho.Errors);
        Result<InstanteDoComando> instante = instantes.Ler();
        return instante.IsFailure ? Result.ValidationFailure(instante.Errors)
            : await cadastro.CadastrarAsync(rascunho.Value!, instante.Value, cancellationToken).ConfigureAwait(false);
    }
}
