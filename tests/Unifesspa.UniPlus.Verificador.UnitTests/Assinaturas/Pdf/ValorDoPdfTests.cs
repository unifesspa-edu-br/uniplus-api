namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas.Pdf;

using System.Text;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

public sealed class ValorDoPdfTests
{
    [Theory(DisplayName = "Valores que significam o mesmo são iguais, ainda que escritos de modo diferente")]
    [InlineData("/Nome", "/N#6fme")]
    [InlineData("(AB)", "<4142>")]
    [InlineData("1", "+1.0")]
    [InlineData("4", "4.")]
    [InlineData("[1 /A (B)]", "[ 1.0/A<42> ]")]
    [InlineData("<</A 1/B[2]>>", "<< /B [2] /A 1 >>")]
    public void MesmoSignificado_SaoIguais(string um, string outro)
    {
        Ler(um).Should().Be(Ler(outro));
        Ler(um).GetHashCode().Should().Be(Ler(outro).GetHashCode());
    }

    [Theory(DisplayName = "Valores que significam coisas diferentes não são iguais")]
    [InlineData("/A", "/a")]
    [InlineData("(A)", "/A")]
    [InlineData("(AB)", "(AC)")]
    [InlineData("1", "1.01")]
    [InlineData("[1 2]", "[2 1]")]
    [InlineData("<</A 1>>", "<</A 2>>")]
    [InlineData("<</A 1>>", "<</B 1>>")]
    [InlineData("<</A 1>>", "<</A 1/B null>>")]
    [InlineData("1 0 R", "2 0 R")]
    [InlineData("1 0 R", "1 1 R")]
    [InlineData("true", "false")]
    public void SignificadosDiferentes_NaoSaoIguais(string um, string outro) => Ler(um).Should().NotBe(Ler(outro));

    [Fact(DisplayName = "Streams são iguais quando o dicionário e os bytes são iguais")]
    public void Streams_ComparamDicionarioEConteudo()
    {
        ValorDoPdf.StreamDoPdf stream = new(Dicionario("<</A 1/B 2>>"), "abc"u8.ToArray());
        ValorDoPdf.StreamDoPdf igual = new(Dicionario("<</B 2/A 1>>"), "abc"u8.ToArray());

        stream.Should().Be(igual);
        stream.GetHashCode().Should().Be(igual.GetHashCode());
        stream.Should().NotBe(igual with { Conteudo = "abd"u8.ToArray() });
        stream.Should().NotBe(igual with { Dados = Dicionario("<</A 1>>") });
    }

    [Theory(DisplayName = "O inteiro pedido precisa existir, ser escrito sem ponto e caber a partir de zero")]
    [InlineData("<<>>")]
    [InlineData("<</A -1>>")]
    [InlineData("<</A 1.0>>")]
    [InlineData("<</A 4.>>")]
    [InlineData("<</A 1.5>>")]
    [InlineData("<</A 2147483648>>")]
    [InlineData("<</A 1 0 R>>")]
    public void InteiroForaDaForma_Lanca(string dicionario) =>
        FluentActions.Invoking(() => Dicionario(dicionario).InteiroObrigatorio("A")).Should().Throw<FormatException>();

    [Fact(DisplayName = "O maior inteiro possível é aceito")]
    public void MaiorInteiro_EAceito() => Dicionario("<</A 2147483647>>").InteiroObrigatorio("A").Should().Be(int.MaxValue);

    private static ValorDoPdf Ler(string escrito) => new LeitorDeValoresDoPdf(Encoding.Latin1.GetBytes(escrito), 0).LerValor();

    private static ValorDoPdf.Dicionario Dicionario(string escrito) => (ValorDoPdf.Dicionario)Ler(escrito);
}
