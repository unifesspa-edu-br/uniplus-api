namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class BancasDaPublicacaoTests
{
    [Fact]
    public void Criar_IdentidadesValidas_PreservaIdentidades()
    {
        Guid publicacao = Guid.NewGuid();
        Guid banca = Guid.NewGuid();
        BancaDaPublicacaoDaFase fase = BancaDaPublicacaoDaFase.Criar(publicacao, banca);
        BancaDaPublicacaoDaEtapa etapa = BancaDaPublicacaoDaEtapa.Criar(publicacao, banca);
        fase.PublicacaoPrevistaId.Should().Be(publicacao);
        fase.BancaId.Should().Be(banca);
        etapa.PublicacaoPrevistaId.Should().Be(publicacao);
        etapa.BancaId.Should().Be(banca);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Criar_IdentidadeVazia_RecusaEmAmbosOsLugares(bool publicacaoVazia)
    {
        Guid publicacao = publicacaoVazia ? Guid.Empty : Guid.NewGuid();
        Guid banca = publicacaoVazia ? Guid.NewGuid() : Guid.Empty;
        Action fase = () => BancaDaPublicacaoDaFase.Criar(publicacao, banca);
        Action etapa = () => BancaDaPublicacaoDaEtapa.Criar(publicacao, banca);
        fase.Should().Throw<ArgumentOutOfRangeException>();
        etapa.Should().Throw<ArgumentOutOfRangeException>();
    }
}
