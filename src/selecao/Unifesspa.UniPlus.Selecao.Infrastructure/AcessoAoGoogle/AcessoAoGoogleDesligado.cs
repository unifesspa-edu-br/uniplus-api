namespace Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>O acesso num ambiente em que a integração está desligada ou incompleta: nenhuma chamada é feita.</summary>
internal sealed class AcessoAoGoogleDesligado(ConfiguracaoDoAcessoAoGoogle configuracao) : IAcessoAoGoogle
{
    public Task<Result<string>> ObterTokenDeAcessoAsync(
        IReadOnlyCollection<string> escopos, CancellationToken cancellationToken) =>
        Task.FromResult(Result<string>.Failure(Recusa()));

    private DomainError Recusa() =>
        configuracao.Situacao == SituacaoDaIntegracaoComOGoogle.LigadaComConfiguracaoIncompleta
            ? new DomainError(
                AcessoAoGoogleErrorCodes.ConfiguracaoIncompleta, "A integração com o Google está com a configuração incompleta.")
            : new DomainError(AcessoAoGoogleErrorCodes.Desligado, "A integração com o Google está desligada.");
}
