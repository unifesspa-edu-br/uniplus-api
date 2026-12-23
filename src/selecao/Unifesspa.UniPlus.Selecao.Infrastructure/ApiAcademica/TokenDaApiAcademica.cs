namespace Unifesspa.UniPlus.Selecao.Infrastructure.ApiAcademica;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Selecao.Infrastructure.TokensDeServico;

/// <summary>O token de acesso à API acadêmica, com a credencial da seção <c>ApiAcademica:OAuth</c>.</summary>
internal sealed class TokenDaApiAcademica : ProvedorDeTokenDeServico
{
    internal const string NomeDoClienteHttp = "api-academica-autenticacao";

    public TokenDaApiAcademica(
        IHttpClientFactory clientes, IOptions<ApiAcademicaOptions> opcoes, ILogger<TokenDaApiAcademica> logger, TimeProvider relogio)
        : base(clientes, NomeDoClienteHttp, LerCredencial(opcoes), logger, relogio)
    {
    }

    protected override Exception CriarFalha(string mensagem, Exception? causa) =>
        causa is null ? new ApiAcademicaAutenticacaoException(mensagem) : new ApiAcademicaAutenticacaoException(mensagem, causa);

    private static CredencialDeServico LerCredencial(IOptions<ApiAcademicaOptions> opcoes)
    {
        ArgumentNullException.ThrowIfNull(opcoes);
        ApiAcademicaOAuthOptions oauth = opcoes.Value.OAuth;

        return new CredencialDeServico
        {
            Servico = "serviço da API acadêmica",
            Secao = $"{ApiAcademicaOptions.SectionName}:{nameof(ApiAcademicaOptions.OAuth)}",
            EnderecoDoToken = oauth.TokenEndpoint,
            ClientId = oauth.ClientId,
            Segredo = oauth.ClientSecret,
            Escopo = oauth.Scope,
            MargemDeRenovacao = TimeSpan.FromSeconds(oauth.MargemDeRenovacaoEmSegundos),
        };
    }
}
