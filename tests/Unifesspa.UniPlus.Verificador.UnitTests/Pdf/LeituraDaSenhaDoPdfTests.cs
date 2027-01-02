namespace Unifesspa.UniPlus.Verificador.UnitTests.Pdf;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Pdf;

/// <summary>Conferem o próprio executável do verificador, iniciado como processo filho.</summary>
public sealed class LeituraDaSenhaDoPdfTests
{
    private static readonly TimeSpan Prazo = TimeSpan.FromSeconds(60);

    [Theory(DisplayName = "Só o PDF que exige senha para abrir pede senha; o protegido só de proprietário e o ilegível não")]
    [InlineData("senha-de-abertura.pdf", LeituraDaSenhaDoPdf.PedeSenha)]
    [InlineData("so-de-proprietario.pdf", LeituraDaSenhaDoPdf.AbreSemSenha)]
    [InlineData("sem-senha.pdf", LeituraDaSenhaDoPdf.AbreSemSenha)]
    [InlineData("corrompido-apos-o-cabecalho.pdf", LeituraDaSenhaDoPdf.AbreSemSenha)]
    public async Task Conferir_NoProcessoFilho_RespondePeloCodigo(string fixture, int esperado) =>
        (await ConferirNoFilho(Cenario.CaminhoDaFixture(fixture))).Should().Be(esperado);

    [Fact(DisplayName = "Arquivo que o filho não consegue abrir é falha, e não resposta sobre a senha")]
    public async Task Conferir_ArquivoInacessivel_Lanca() =>
        await FluentActions.Awaiting(() => ConferirNoFilho(Cenario.CaminhoDaFixture("arquivo-ausente.pdf")))
            .Should().ThrowAsync<InvalidOperationException>();

    private static async Task<int?> ConferirNoFilho(string caminho)
    {
        using ProcessoDeLeitura leitura = new();
        return await leitura.ExecutarAsync([LeituraDaSenhaDoPdf.Comando, caminho], Prazo, CancellationToken.None);
    }
}
