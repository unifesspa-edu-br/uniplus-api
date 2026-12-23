namespace Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Results;

using Services;
using Services.Inscricoes;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

public static class DescartarCorrecaoPendenteCommandHandler
{
    public static async Task<Result> Handle(DescartarCorrecaoPendenteCommand command, AcessoAoDocumentoDaInscricao acesso,
        DescarteDaCorrecaoPendente descarte, ICorrecaoPendenteRepository repositorioDeCorrecoes, IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(descarte);
        ArgumentNullException.ThrowIfNull(repositorioDeCorrecoes);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        Result<Inscricao> inscricao = await acesso.ResolverInscricaoParaRemocaoAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (inscricao.IsFailure) return Result.Failure(inscricao.Error!);
        CorrecoesDaInscricao correcoes = await repositorioDeCorrecoes.ObterDaInscricaoAsync(inscricao.Value!.Id, cancellationToken).ConfigureAwait(false);
        Result resultado = await descarte.DescartarAsync(inscricao.Value!, correcoes, cancellationToken).ConfigureAwait(false);
        if (resultado.IsSuccess) await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return resultado;
    }
}
