namespace Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

using System.Diagnostics;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Primeiro passo: troca o token do pod por um token federado do Google.</summary>
internal sealed class TrocaDoTokenDoPod(ConfiguracaoDoAcessoAoGoogle configuracao, ChamadaAoGoogle chamada)
{
    private const PassoDoAcessoAoGoogle Passo = PassoDoAcessoAoGoogle.TrocaDoTokenDoPod;

    private static readonly Uri Endereco = new("https://sts.googleapis.com/v1/token");

    public async Task<Result<string>> TrocarAsync(CancellationToken cancellationToken)
    {
        Result<string> tokenDoPod = await LerTokenDoPodAsync(cancellationToken).ConfigureAwait(false);
        if (tokenDoPod.IsFailure)
        {
            return tokenDoPod;
        }

        using HttpRequestMessage requisicao = new(HttpMethod.Post, Endereco) { Content = Pedido(tokenDoPod.Value!) };
        Result<TokenEmitidoPeloGoogle> federado = await chamada
            .EnviarAsync<TokenEmitidoPeloGoogle>(Passo, requisicao, cancellationToken)
            .ConfigureAwait(false);

        return federado.IsSuccess ? Result<string>.Success(federado.Value!.Valor) : Result<string>.Failure(federado.Error!);
    }

    // Lido a cada troca: o Kubernetes renova o arquivo antes de o token vencer.
    private async Task<Result<string>> LerTokenDoPodAsync(CancellationToken cancellationToken)
    {
        try
        {
            string conteudo = await File
                .ReadAllTextAsync(configuracao.Opcoes.TokenFile, cancellationToken)
                .ConfigureAwait(false);

            return string.IsNullOrWhiteSpace(conteudo)
                ? FalharNaLeitura("arquivo do token vazio")
                : Result<string>.Success(conteudo.Trim());
        }
        catch (Exception falha) when (falha is IOException or UnauthorizedAccessException)
        {
            return FalharNaLeitura(falha.GetType().Name);
        }
    }

    private Result<string> FalharNaLeitura(string causa)
    {
        using Activity? atividade = RastreamentoDoAcessoAoGoogle.Iniciar(Passo);
        atividade?.SetStatus(ActivityStatusCode.Error);

        return chamada.Falhar<string>(Passo, causa);
    }

    private FormUrlEncodedContent Pedido(string tokenDoPod) => new(new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["grant_type"] = "urn:ietf:params:oauth:grant-type:token-exchange",
        ["audience"] = configuracao.AudienceDoSts,
        ["scope"] = "https://www.googleapis.com/auth/cloud-platform",
        ["requested_token_type"] = "urn:ietf:params:oauth:token-type:access_token",
        ["subject_token_type"] = "urn:ietf:params:oauth:token-type:jwt",
        ["subject_token"] = tokenDoPod,
    });
}
