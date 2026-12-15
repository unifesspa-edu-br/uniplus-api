namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class OcorrenciaDaPublicacaoTests
{
    [Fact]
    public void DoItem_ItemInformado_CriaOcorrenciaSemChamadaNemBanca()
    {
        OcorrenciaDaPublicacao ocorrencia = OcorrenciaDaPublicacao.DoItem("item");

        ocorrencia.ItemDoEdital.Should().Be("item");
        ocorrencia.ChamadaId.Should().BeNull();
        ocorrencia.BancaId.Should().BeNull();
    }

    [Fact]
    public void Equals_MesmoItemChamadaEBanca_SaoIguaisPorValor()
    {
        Guid chamada = Guid.NewGuid();
        Guid banca = Guid.NewGuid();

        new OcorrenciaDaPublicacao("item", chamada, banca).Should().Be(new OcorrenciaDaPublicacao("item", chamada, banca));
    }

    [Theory]
    [InlineData("item", false, true)]
    [InlineData("outro", true, true)]
    [InlineData("item", true, false)]
    public void Equals_UmaDasTresPartesDiferente_SaoDistintas(string item, bool mesmaChamada, bool mesmaBanca)
    {
        Guid chamada = Guid.NewGuid();
        Guid banca = Guid.NewGuid();
        OcorrenciaDaPublicacao ocorrencia = new("item", chamada, banca);

        OcorrenciaDaPublicacao outra = new(item, mesmaChamada ? chamada : Guid.NewGuid(), mesmaBanca ? banca : Guid.NewGuid());

        ocorrencia.Should().NotBe(outra);
    }
}
