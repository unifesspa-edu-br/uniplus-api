namespace Unifesspa.UniPlus.Selecao.Infrastructure.Geo;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Selecao.Infrastructure.TokensDeServico;

/// <summary>O token de acesso ao Geo, com a credencial da seção <c>Geo:OAuth</c>.</summary>
internal sealed class GeoTokenProvider : ProvedorDeTokenDeServico
{
    /// <summary>Nome do cliente HTTP que fala com o endpoint de token — à parte do cliente de consulta ao Geo.</summary>
    internal const string NomeDoClienteHttp = "geo-autenticacao";

    public GeoTokenProvider(
        IHttpClientFactory clientes, IOptions<GeoOptions> opcoes, ILogger<GeoTokenProvider> logger, TimeProvider relogio)
        : base(clientes, NomeDoClienteHttp, LerCredencial(opcoes), logger, relogio)
    {
    }

    protected override Exception CriarFalha(string mensagem, Exception? causa) =>
        causa is null ? new GeoAutenticacaoException(mensagem) : new GeoAutenticacaoException(mensagem, causa);

    private static CredencialDeServico LerCredencial(IOptions<GeoOptions> opcoes)
    {
        ArgumentNullException.ThrowIfNull(opcoes);
        GeoOAuthOptions oauth = opcoes.Value.OAuth;

        return new CredencialDeServico
        {
            Servico = "Geo",
            Secao = $"{GeoOptions.SectionName}:{nameof(GeoOptions.OAuth)}",
            EnderecoDoToken = oauth.TokenEndpoint,
            ClientId = oauth.ClientId,
            Segredo = oauth.ClientSecret,
            Escopo = oauth.Scope,
            MargemDeRenovacao = TimeSpan.FromSeconds(oauth.MargemDeRenovacaoEmSegundos),
        };
    }
}
