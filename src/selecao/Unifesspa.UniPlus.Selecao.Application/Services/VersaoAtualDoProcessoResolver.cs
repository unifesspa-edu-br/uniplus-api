namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Entities;
using Domain.Interfaces;

using Kernel.Results;

public static class VersaoAtualDoProcessoResolver
{
    public static async Task<Result<VersaoConfiguracao>> ResolverAsync(
        Guid processoSeletivoId,
        IProcessoSeletivoRepository processos,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(processos);
        VersaoConfiguracao? versao = await processos.ObterVersaoAtualAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        return versao is null
            ? Result<VersaoConfiguracao>.Failure(AcessoAoProcesso.NaoEncontrado())
            : Result<VersaoConfiguracao>.Success(versao);
    }
}
