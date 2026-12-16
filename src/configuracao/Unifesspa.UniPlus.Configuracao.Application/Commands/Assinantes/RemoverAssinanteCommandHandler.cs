namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Remove o cadastro de quem nunca aceitou o papel e cancela o aviso que ainda não saiu.</summary>
public static class RemoverAssinanteCommandHandler
{
    public static async Task<Result> Handle(
        RemoverAssinanteCommand command, IRepositorioDosAssinantes repositorio, ConviteDeAceiteDoAssinante convite,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(convite);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        Result<PessoaCadastradaParaAssinar> aberta = await AcaoSobreAssinante.AbrirAsync(
            repositorio, command.UnidadeId, command.Id, command.VersaoEsperada, cancellationToken).ConfigureAwait(false);
        return aberta.Value is { } pessoa
            ? await RemoverAsync(pessoa, repositorio, convite, unitOfWork, cancellationToken).ConfigureAwait(false)
            : Result.ValidationFailure(aberta.Errors);
    }

    private static async Task<Result> RemoverAsync(
        PessoaCadastradaParaAssinar pessoa, IRepositorioDosAssinantes repositorio, ConviteDeAceiteDoAssinante convite,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result remocao = pessoa.Remover();
        if (remocao.IsFailure)
        {
            return remocao;
        }

        await convite.CancelarEmAbertoAsync(pessoa, cancellationToken).ConfigureAwait(false);
        repositorio.Remover(pessoa);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
