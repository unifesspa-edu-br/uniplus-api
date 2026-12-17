namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;

using Kernel.Results;

public sealed record ParteDoEnvioLida(GeracaoDeEnvioAoInep Envio, IReadOnlyList<Guid> InscricaoIds);

public sealed class LeitorDoEnvioDaEdicao(IGeracaoDeEnvioAoInepRepository geracoes)
{
    public async Task<Result<GeracaoDeEnvioAoInep>> ObterEnvioAsync(Guid processoId, Guid etapaId,
        string edicao, Guid envioId, CancellationToken cancellationToken)
    {
        GeracaoDeEnvioAoInep? envio = await geracoes.ObterAsync(processoId, etapaId, edicao, envioId, cancellationToken).ConfigureAwait(false);
        return envio is null
            ? Result<GeracaoDeEnvioAoInep>.Failure(new DomainError(NotasDoEnemErrorCodes.EnvioAoInepNaoEncontrado,
                "O envio informado não pertence a esta edição do processo."))
            : Result<GeracaoDeEnvioAoInep>.Success(envio);
    }

    public async Task<Result<ParteDoEnvioLida>> ObterParteAsync(Guid processoId, Guid etapaId,
        string edicao, Guid envioId, int numeroDaParte, CancellationToken cancellationToken)
    {
        Result<GeracaoDeEnvioAoInep> envio = await ObterEnvioAsync(processoId, etapaId, edicao, envioId, cancellationToken).ConfigureAwait(false);
        if (envio.IsFailure) return Result<ParteDoEnvioLida>.ValidationFailure(envio.Errors);
        IReadOnlyList<Guid> ids = envio.Value!.InscricaoIdsDaParte(numeroDaParte);
        return ids.Count == 0
            ? Result<ParteDoEnvioLida>.Failure(new DomainError(NotasDoEnemErrorCodes.ParteDoEnvioNaoEncontrada,
                "A parte informada não foi encontrada."))
            : Result<ParteDoEnvioLida>.Success(new(envio.Value, ids));
    }
}
