namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;

using Kernel.Results;

public static class VersaoAtualDoProcessoResolver
{
    public static async Task<Result<EnvelopeReidratado>> EnvelopeAtualAsync(
        Guid processoSeletivoId, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs, CancellationToken cancellationToken)
    {
        Result<VersaoConfiguracao> versao = await ResolverAsync(processoSeletivoId, processos, cancellationToken).ConfigureAwait(false);
        return versao.IsFailure ? Result<EnvelopeReidratado>.Failure(versao.Error!) : ContextoDaVersaoFixadaResolver.Reidratar(versao.Value!, codecs);
    }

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
