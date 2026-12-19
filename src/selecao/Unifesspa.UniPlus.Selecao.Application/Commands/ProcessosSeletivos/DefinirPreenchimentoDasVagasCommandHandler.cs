namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Vagas;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

public static class DefinirPreenchimentoDasVagasCommandHandler
{
    public static async Task<Result> Handle(DefinirPreenchimentoDasVagasCommand command,
        IProcessoSeletivoRepository repositorio, IRegraCatalogoReader catalogo,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        Result<ProcessoSeletivo> obtido = await ProcessoSeletivoEmEdicao
            .ObterAsync(repositorio, command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return obtido.IsFailure ? Result.Failure(obtido.Error!)
            : await AplicarAsync(command, obtido.Value!, catalogo, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AplicarAsync(DefinirPreenchimentoDasVagasCommand command,
        ProcessoSeletivo processo, IRegraCatalogoReader catalogo, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        PreenchimentoDeclarado declarado = await ResolucaoDasRegrasDoPreenchimento
            .ResolverAsync(command, catalogo, cancellationToken).ConfigureAwait(false);
        Result resultado = processo.DefinirPreenchimentoDasVagas(declarado);
        return resultado.IsFailure ? Result.ValidationFailure(resultado.Errors)
            : await DefinirProvaPresencialCommandHandler.SalvarAsync(unitOfWork, cancellationToken).ConfigureAwait(false);
    }
}
