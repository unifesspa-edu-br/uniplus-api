namespace Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;

using Domain.Entities;

using Kernel.Results;

using Services;
using Services.Inscricoes;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

public static class DescartarCorrecaoPendenteCommandHandler
{
    public static async Task<Result> Handle(DescartarCorrecaoPendenteCommand command, AcessoAoDocumentoDaInscricao acesso,
        DescarteDaCorrecaoPendente descarte, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(descarte);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        Result<Inscricao> inscricao = await acesso.ResolverInscricaoParaRemocaoAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (inscricao.IsFailure) return Result.Failure(inscricao.Error!);
        Result resultado = await descarte.DescartarAsync(inscricao.Value!, cancellationToken).ConfigureAwait(false);
        if (resultado.IsSuccess) await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return resultado;
    }
}
