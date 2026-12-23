namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

public sealed class ConteudoCompletadoEmBlocosTests
{
    [Fact]
    public void ParaBytes_TemOTamanhoDoCabecalhoOCabecalhoOTextoEOPreenchimento() =>
        new ConteudoCompletadoEmBlocos([7, 8], [9]).ParaBytes(tamanhoDoBloco: 10).Should().Equal(0, 0, 0, 2, 7, 8, 9, 0, 0, 0);

    [Theory]
    [InlineData(4, 10)]
    [InlineData(5, 20)]
    public void ParaBytes_CompletaSoOUltimoBloco(int bytesDoTexto, int esperado)
    {
        byte[] texto = [.. Enumerable.Repeat((byte)9, bytesDoTexto)];

        new ConteudoCompletadoEmBlocos([7, 8], texto).ParaBytes(tamanhoDoBloco: 10).Should().HaveCount(esperado);
    }

    [Fact]
    public void DeBytes_SeparaOCabecalhoDoTextoSemOPreenchimento()
    {
        ConteudoCompletadoEmBlocos lido = ConteudoCompletadoEmBlocos.DeBytes([0, 0, 0, 2, 7, 8, 9, 0, 0, 0]);

        lido.Cabecalho.Should().Equal(7, 8);
        lido.Texto.Should().Equal(9);
    }

    [Theory]
    [InlineData(new byte[] { 0, 0 })]
    [InlineData(new byte[] { 0, 0, 0, 9, 7, 8 })]
    [InlineData(new byte[] { 255, 255, 255, 255, 7, 8 })]
    public void DeBytes_TamanhoDoCabecalhoQueNaoConfere_Falha(byte[] conteudo) =>
        FluentActions.Invoking(() => ConteudoCompletadoEmBlocos.DeBytes(conteudo)).Should().Throw<FormatException>();

    [Fact]
    public void ParaBytes_TextoComCaractereNulo_Falha() =>
        FluentActions.Invoking(() => new ConteudoCompletadoEmBlocos([7], [9, 0, 9]).ParaBytes(tamanhoDoBloco: 10))
            .Should().Throw<InvalidOperationException>();
}
