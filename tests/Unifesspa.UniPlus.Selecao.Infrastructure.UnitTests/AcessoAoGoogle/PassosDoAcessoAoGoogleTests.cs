namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.AcessoAoGoogle;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;

public sealed class PassosDoAcessoAoGoogleTests
{
    [Fact]
    public async Task ConfiguracaoCompleta_FazOsTresPassosNaOrdemEEntregaOToken()
    {
        using CenarioDoAcessoAoGoogle cenario = new();

        Result<string> resultado = await cenario.ObterTokenAsync();

        resultado.Value.Should().Be(GoogleFalso.TokenDeAcesso);
        cenario.Google.Chamadas.Select(static chamada => chamada.Endereco.AbsoluteUri).Should().Equal(
            "https://sts.googleapis.com/v1/token",
            "https://iamcredentials.googleapis.com/v1/projects/-/serviceAccounts/salas%40projeto-ficticio.iam.gserviceaccount.example:signJwt",
            "https://oauth2.googleapis.com/token");
        cenario.Google.Chamadas.Should().OnlyContain(static chamada => chamada.Metodo == HttpMethod.Post);
    }

    [Fact]
    public async Task PrimeiroPasso_TrocaOTokenDoPodPeloTokenFederado()
    {
        using CenarioDoAcessoAoGoogle cenario = new();

        await cenario.ObterTokenAsync();

        Campos(cenario.Google.Chamadas[0]).Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["grant_type"] = "urn:ietf:params:oauth:grant-type:token-exchange",
            ["audience"] = $"//iam.googleapis.com/{CenarioDoAcessoAoGoogle.Provedor}",
            ["scope"] = "https://www.googleapis.com/auth/cloud-platform",
            ["requested_token_type"] = "urn:ietf:params:oauth:token-type:access_token",
            ["subject_token_type"] = "urn:ietf:params:oauth:token-type:jwt",
            ["subject_token"] = CenarioDoAcessoAoGoogle.TokenDoPod,
        });
    }

    [Fact]
    public async Task SegundoPasso_PedeAAssinaturaEmNomeDaContaOrganizadora()
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        long agora = cenario.Relogio.GetUtcNow().ToUnixTimeSeconds();

        await cenario.ObterTokenAsync("https://escopo.example/sala", CenarioDoAcessoAoGoogle.Escopo);

        cenario.Google.Chamadas[1].Autorizacao.Should().Be($"Bearer {GoogleFalso.TokenFederado}");
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(PedidoAAssinar(cenario.Google.Chamadas[1]))!
            .ToDictionary(static par => par.Key, static par => par.Value.ToString()).Should().BeEquivalentTo(
                DeclaracoesEsperadas(agora, $"{CenarioDoAcessoAoGoogle.Escopo} https://escopo.example/sala"));
    }

    [Fact]
    public async Task TokenFederadoValido_PreservaAlfabetoEPreenchimento()
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        const string token = "token-ficticio._~+/==";
        string corpo = JsonSerializer.Serialize(new { access_token = token, expires_in = 3600 });
        cenario.Google.Responder(GoogleFalso.TrocaDoTokenDoPod, HttpStatusCode.OK, corpo);

        Result<string> resultado = await cenario.ObterTokenAsync();

        resultado.IsSuccess.Should().BeTrue();
        cenario.Google.Chamadas[1].Autorizacao.Should().Be($"Bearer {token}");
    }

    [Fact]
    public async Task TerceiroPasso_TrocaOPedidoAssinadoPeloTokenDeAcesso()
    {
        using CenarioDoAcessoAoGoogle cenario = new();

        await cenario.ObterTokenAsync();

        Campos(cenario.Google.Chamadas[2]).Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
            ["assertion"] = GoogleFalso.PedidoAssinado,
        });
        cenario.Google.Chamadas[2].Autorizacao.Should().BeNull();
    }

    private static Dictionary<string, string> Campos(ChamadaRecebida chamada) =>
        chamada.Corpo.Split('&').Select(static campo => campo.Split('=', 2)).ToDictionary(
            static par => Uri.UnescapeDataString(par[0]), static par => Uri.UnescapeDataString(par[1]));

    private static string PedidoAAssinar(ChamadaRecebida chamada)
    {
        using JsonDocument corpo = JsonDocument.Parse(chamada.Corpo);

        return corpo.RootElement.GetProperty("payload").GetString()!;
    }

    private static Dictionary<string, string> DeclaracoesEsperadas(long agora, string escopos) => new()
    {
        ["iss"] = CenarioDoAcessoAoGoogle.ContaDeServico,
        ["sub"] = CenarioDoAcessoAoGoogle.ContaOrganizadora,
        ["scope"] = escopos,
        ["aud"] = "https://oauth2.googleapis.com/token",
        ["iat"] = $"{agora}",
        ["exp"] = $"{agora + 3600}",
    };
}
