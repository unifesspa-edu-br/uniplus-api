namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Cryptography;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

public sealed class ConsultaDasChavesNoVaultTests
{
    private const string CifraSemDados = "cifra";
    private const string HmacSemDados = "hmac";

    private static readonly ChaveDoVault ChaveDeCifra = new("chave-de-cifra", UsoDaChaveDoVault.CifrarEDecifrar);
    private static readonly ChaveDoVault ChaveDeHmac = new("chave-na-versao-3", UsoDaChaveDoVault.CalcularHmac);

    [Fact]
    public async Task ConsultarAsync_CifraQueDevolveOValor_RespondeSemMotivoDeFalha()
    {
        await using TransitDeTeste transit = await IniciarQueDecifraAsync(static cifrado => cifrado);

        (await ConsultarAsync(transit, ChaveDeCifra)).Should().BeNull();
        transit.Pedidos.Select(static pedido => pedido.Operacao).Should().Equal("encrypt", "decrypt");
    }

    [Fact]
    public async Task ConsultarAsync_Cifra_PedeCifraConvergenteSemContextoParaOVaultNaoCriarAChave()
    {
        await using TransitDeTeste transit = await IniciarQueDecifraAsync(static cifrado => cifrado);

        await ConsultarAsync(transit, ChaveDeCifra);

        JsonElement cifrar = transit.Pedidos.First().Corpo;
        cifrar.GetProperty("convergent_encryption").GetBoolean().Should().BeTrue();
        TemValor(cifrar, "context").Should().BeFalse();
    }

    [Fact]
    public async Task ConsultarAsync_CifraQueDevolveOutroValor_InformaRespostaInvalida()
    {
        await using TransitDeTeste transit = await IniciarQueDecifraAsync(static _ => "b3V0cm8=");

        (await ConsultarAsync(transit, ChaveDeCifra)).Should().Be(ConsultaDasChavesNoVault.RespostaInvalida);
    }

    [Fact]
    public async Task ConsultarAsync_Hmac_UsaAVersaoFixaDaChave()
    {
        await using TransitDeTeste transit = await TransitDeTeste.IniciarAsync(static _ => TransitDeTeste.Dados(new { hmac = "vault:v3:eA==" }));

        (await ConsultarAsync(transit, ChaveDeHmac)).Should().BeNull();
        (string operacao, JsonElement corpo) = transit.Pedidos.Should().ContainSingle().Subject;
        operacao.Should().Be("hmac");
        corpo.GetProperty("key_version").GetInt32().Should().Be(3);
    }

    [Fact]
    public async Task ConsultarAsync_HmacVazio_InformaRespostaInvalida()
    {
        await using TransitDeTeste transit = await TransitDeTeste.IniciarAsync(static _ => TransitDeTeste.Dados(new { hmac = "" }));

        (await ConsultarAsync(transit, ChaveDeHmac)).Should().Be(ConsultaDasChavesNoVault.RespostaInvalida);
    }

    [Theory]
    [InlineData(CifraSemDados, "{}")]
    [InlineData(CifraSemDados, """{"data":{}}""")]
    [InlineData(HmacSemDados, "{}")]
    [InlineData(HmacSemDados, """{"data":{}}""")]
    public async Task ConsultarAsync_RespostaSemOsDadosEsperados_InformaRespostaInvalida(string nome, string corpo)
    {
        await using TransitDeTeste transit = await TransitDeTeste.IniciarAsync(_ => Results.Text(corpo, "application/json"));
        ChaveDoVault chave = nome == CifraSemDados ? ChaveDeCifra : ChaveDeHmac;

        (await ConsultarAsync(transit, chave)).Should().Be(ConsultaDasChavesNoVault.RespostaInvalida);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"data":{}}""")]
    public async Task ConsultarAsync_DecifraSemOsDadosEsperados_InformaRespostaInvalida(string corpo)
    {
        await using TransitDeTeste transit = await TransitDeTeste.IniciarAsync(operacao => operacao == "encrypt"
            ? TransitDeTeste.Dados(new { ciphertext = "vault:v1:cifrado" })
            : Results.Text(corpo, "application/json"));

        (await ConsultarAsync(transit, ChaveDeCifra)).Should().Be(ConsultaDasChavesNoVault.RespostaInvalida);
    }

    [Theory]
    [InlineData(403, "permission denied", "ausente ou sem permissão")]
    [InlineData(400, "encryption key not found", "não encontrada")]
    [InlineData(400, "convergent encryption requires derivation to be enabled, so context is required", "não encontrada")]
    [InlineData(400, "texto-secreto-do-vault", "falha HTTP 400")]
    [InlineData(503, "Vault is sealed", "falha HTTP 503")]
    public async Task ConsultarAsync_RecusaDoVault_InformaOMotivoSemRepetirAMensagem(int estado, string mensagem, string motivo)
    {
        await using TransitDeTeste transit = await TransitDeTeste.IniciarAsync(_ => TransitDeTeste.Recusa(estado, mensagem));

        (await ConsultarAsync(transit, ChaveDeCifra)).Should().Be(motivo);
    }

    [Fact]
    public async Task ConsultarAsync_RespostaQueNaoEJson_InformaRespostaInvalida()
    {
        await using TransitDeTeste transit = await TransitDeTeste.IniciarAsync(static _ => Results.Text("<html></html>"));

        (await ConsultarAsync(transit, ChaveDeCifra)).Should().Be(ConsultaDasChavesNoVault.RespostaInvalida);
    }

    [Fact]
    public async Task ConsultarAsync_VaultForaDoAr_InformaQueNaoHaConexao()
    {
        using ConsultaDasChavesNoVault consulta = TransitDeTeste.CriarConsulta("http://127.0.0.1:1");

        (await consulta.ConsultarAsync(ChaveDeCifra)).Should().Be(ConsultaDasChavesNoVault.SemConexao);
    }

    [Fact]
    public async Task ConsultarAsync_LoginRecusadoPeloVaultSelado_VoltaAResponderDepoisDaAbertura()
    {
        await using CifraLigadaAoVaultSimulado cenario = new();
        cenario.Vault.Ligar();
        cenario.Vault.StatusDoLogin = 503;
        using ConsultaDasChavesNoVault consulta = cenario.CriarConsultaDasChaves();
        (await consulta.ConsultarAsync(ChaveDeHmac)).Should().Be("falha HTTP 503");
        cenario.Vault.StatusDoLogin = 200;

        (await consulta.ConsultarAsync(ChaveDeHmac)).Should().BeNull();

        cenario.Vault.Logins.Should().Be(2);
    }

    private static async Task<string?> ConsultarAsync(TransitDeTeste transit, ChaveDoVault chave)
    {
        using ConsultaDasChavesNoVault consulta = transit.CriarConsulta();
        return await consulta.ConsultarAsync(chave);
    }

    private static async Task<TransitDeTeste> IniciarQueDecifraAsync(Func<string, string> decifrar)
    {
        TransitDeTeste? transit = null;
        transit = await TransitDeTeste.IniciarAsync(operacao => operacao == "encrypt"
            ? TransitDeTeste.Dados(new { ciphertext = "vault:v1:cifrado" })
            : TransitDeTeste.Dados(new { plaintext = decifrar(transit!.Pedidos.First().Corpo.GetProperty("plaintext").GetString()!) }));
        return transit;
    }

    private static bool TemValor(JsonElement corpo, string propriedade) =>
        corpo.TryGetProperty(propriedade, out JsonElement valor) && valor.ValueKind != JsonValueKind.Null;
}
