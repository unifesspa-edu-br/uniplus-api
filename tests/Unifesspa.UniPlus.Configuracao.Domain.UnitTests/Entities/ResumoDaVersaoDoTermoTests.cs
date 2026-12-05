namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;

public sealed class ResumoDaVersaoDoTermoTests
{
    private const string Texto = "Declaro que li e aceito os termos de uso dos meus dados.";
    private const string BaseLegal = "Lei 13.709/2018, art. 7º, I";
    private static readonly DateTimeOffset PromovidaEm = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Promover_ConteudoConhecido_ProduzResumoFixado()
    {
        TermoConsentimentoVersao versao = Promover(Texto, BaseLegal);

        versao.Hash.Should().Be("3f457cdc38b522f6917bf081ec34409c0df664b7919e49686927e49df432e825");
    }

    [Fact]
    public void Promover_MesmoConteudo_ProduzMesmoResumo()
    {
        Promover(Texto, BaseLegal).Hash.Should().Be(Promover(Texto, BaseLegal).Hash);
    }

    [Fact]
    public void Promover_FronteiraEntreCamposDiferente_ProduzResumoDiferente()
    {
        Promover("AB", "C").Hash.Should().NotBe(Promover("A", "BC").Hash);
    }

    private static TermoConsentimentoVersao Promover(string texto, string baseLegal) =>
        TermoConsentimentoVersao.Promover(Guid.Parse("00000000-0000-7000-8000-000000000001"), 1, texto, baseLegal, PromovidaEm, "revisor");
}
