namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class BancasDaPublicacaoTests
{
    private static readonly ChaveLocal Chave = ChaveLocal.Criar("banca_a").Value;

    [Fact]
    public void Criar_ArgumentosValidos_PreservaChavePosicaoESemIdentidadeDaBanca()
    {
        Guid publicacao = Guid.NewGuid();
        BancaDaPublicacaoDaFase fase = BancaDaPublicacaoDaFase.Criar(publicacao, Chave, 2);
        BancaDaPublicacaoDaEtapa etapa = BancaDaPublicacaoDaEtapa.Criar(publicacao, Chave, 3);
        fase.PublicacaoPrevistaId.Should().Be(publicacao);
        fase.Chave.Should().Be(Chave);
        fase.Posicao.Should().Be(2);
        fase.BancaId.Should().BeNull();
        etapa.PublicacaoPrevistaId.Should().Be(publicacao);
        etapa.Chave.Should().Be(Chave);
        etapa.Posicao.Should().Be(3);
        etapa.BancaId.Should().BeNull();
    }

    [Fact]
    public void ResolverBanca_IdentidadeDada_GuardaEAnulaQuandoNula()
    {
        BancaDaPublicacaoDaFase fase = BancaDaPublicacaoDaFase.Criar(Guid.NewGuid(), Chave, 1);
        Guid banca = Guid.NewGuid();

        fase.ResolverBanca(banca);
        fase.BancaId.Should().Be(banca);

        fase.ResolverBanca(null);
        fase.BancaId.Should().BeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Criar_PublicacaoVaziaOuPosicaoMenorQueUm_RecusaEmAmbosOsLugares(bool publicacaoVazia)
    {
        Guid publicacao = publicacaoVazia ? Guid.Empty : Guid.NewGuid();
        int posicao = publicacaoVazia ? 1 : 0;
        Action fase = () => BancaDaPublicacaoDaFase.Criar(publicacao, Chave, posicao);
        Action etapa = () => BancaDaPublicacaoDaEtapa.Criar(publicacao, Chave, posicao);
        fase.Should().Throw<ArgumentOutOfRangeException>();
        etapa.Should().Throw<ArgumentOutOfRangeException>();
    }
}
