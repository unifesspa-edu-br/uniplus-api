namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas.Pdf;

using System.Globalization;
using System.Text;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

public sealed class LeitorDeValoresDoPdfTests
{
    [Fact(DisplayName = "As constantes, o nome vazio e a referência são lidos")]
    public void ValoresSimples_SaoLidos()
    {
        Ler("null").Should().Be(new ValorDoPdf.Nulo());
        Ler("true").Should().Be(new ValorDoPdf.Booleano(Valor: true));
        Ler("false").Should().Be(new ValorDoPdf.Booleano(Valor: false));
        Ler("/").Should().Be(new ValorDoPdf.Nome(string.Empty));
        Ler("12 \n 3 R").Should().Be(new ValorDoPdf.Referencia(12, 3));
    }

    [Theory(DisplayName = "O número é lido com sinal, com ponto e com até 28 caracteres")]
    [InlineData("0", "0")]
    [InlineData("-12.50", "-12.5")]
    [InlineData(".5", "0.5")]
    [InlineData("4.", "4")]
    [InlineData("0.12345678901234567890123456", "0.12345678901234567890123456")]
    public void Numero_ELido(string escrito, string esperado) =>
        Ler(escrito).Should().Be(new ValorDoPdf.Numero(decimal.Parse(esperado, CultureInfo.InvariantCulture)));

    [Fact(DisplayName = "Números seguidos numa lista não viram referência")]
    public void NumerosSeguidos_NaoViramReferencia() =>
        Ler("[1 0 2 0 R 7]").Should().Be(new ValorDoPdf.Lista(
            [new ValorDoPdf.Numero(1), new ValorDoPdf.Numero(0), new ValorDoPdf.Referencia(2, 0), new ValorDoPdf.Numero(7)]));

    [Theory(DisplayName = "O texto entre parênteses é decodificado")]
    [InlineData("(a(b)c)", "a(b)c")]
    [InlineData(@"(\(\)\\\n\r\t\b\f)", "()\\\n\r\t\b\f")]
    [InlineData(@"(\101\60\0)", "A0\0")]
    [InlineData(@"(\1012)", "A2")]
    [InlineData("(a\\\r\nb\\\nc)", "abc")]
    [InlineData("(a\r\nb\rc\nd)", "a\nb\nc\nd")]
    [InlineData("(% não é comentário)", "% não é comentário")]
    public void TextoEntreParenteses_EDecodificado(string escrito, string esperado) =>
        Ler(escrito).Should().Be(new ValorDoPdf.Texto(Encoding.Latin1.GetBytes(esperado)));

    [Theory(DisplayName = "O que não tem a forma prevista é recusado")]
    [InlineData("")]
    [InlineData("<</A 1/A 1>>")]
    [InlineData("<</A 1/#41 1>>")]
    [InlineData("<</A>>")]
    [InlineData("<<(A) 1>>")]
    [InlineData("<</A 1")]
    [InlineData("[1 2")]
    [InlineData("--1")]
    [InlineData("1.2.3")]
    [InlineData("1e5")]
    [InlineData("+")]
    [InlineData("0.123456789012345678901234567")]
    [InlineData("(sem fim")]
    [InlineData(@"(sem fim\)")]
    [InlineData(@"(\q)")]
    [InlineData(@"(\400)")]
    [InlineData("<41")]
    [InlineData("<414>")]
    [InlineData("<41 42>")]
    [InlineData("<4G>")]
    [InlineData("/A#4")]
    [InlineData("/A#GG")]
    [InlineData("/A#00")]
    [InlineData("True")]
    [InlineData("nulo")]
    [InlineData("{1}")]
    [InlineData(")")]
    [InlineData("% comentário\n1")]
    [InlineData("[1 % comentário\n2]")]
    public void ForaDaForma_ERecusado(string escrito) =>
        FluentActions.Invoking(() => Ler(escrito)).Should().Throw<FormatException>();

    [Theory(DisplayName = "Listas e dicionários podem ter 32 níveis, e não 33")]
    [InlineData("[", "]")]
    [InlineData("<</A", ">>")]
    public void Niveis_VaoAte32(string abre, string fecha)
    {
        FluentActions.Invoking(() => Ler(Aninhado(32))).Should().NotThrow();
        FluentActions.Invoking(() => Ler(Aninhado(33))).Should().Throw<FormatException>();

        string Aninhado(int niveis) =>
            $"{string.Concat(Enumerable.Repeat(abre, niveis))} 1 {string.Concat(Enumerable.Repeat(fecha, niveis))}";
    }

    [Fact(DisplayName = "Podem ser lidos 10.000 valores, contada a lista que os contém, e não um a mais")]
    public void Valores_VaoAteDezMil()
    {
        FluentActions.Invoking(() => Ler(ListaCom(9_999))).Should().NotThrow();
        FluentActions.Invoking(() => Ler(ListaCom(10_000))).Should().Throw<FormatException>();

        static string ListaCom(int itens) => $"[{string.Concat(Enumerable.Repeat("1 ", itens))}]";
    }

    [Fact(DisplayName = "O texto em hexadecimal guarda onde está no arquivo, sem que isso conte na comparação")]
    public void TextoHexadecimal_GuardaAPosicao()
    {
        ValorDoPdf.Texto texto = (ValorDoPdf.Texto)new LeitorDeValoresDoPdf("ab <4142> "u8.ToArray(), 2).LerValor();

        texto.PosicaoEmHexadecimal.Should().Be((3, 9));
        texto.Should().Be(Ler("<4142>")).And.Be(Ler("(AB)"));
        Ler("(AB)").Should().BeOfType<ValorDoPdf.Texto>().Which.PosicaoEmHexadecimal.Should().BeNull();
    }

    [Fact(DisplayName = "O texto hexadecimal decodificado pode ter 128 KB, e não um byte a mais")]
    public void TextoHexadecimal_VaiAte128KB()
    {
        const int Limite = 128 * 1024;

        Ler($"<{new string('0', Limite * 2)}>").Should().BeOfType<ValorDoPdf.Texto>().Which.Bytes.Length.Should().Be(Limite);
        FluentActions.Invoking(() => Ler($"<{new string('0', (Limite + 1) * 2)}>")).Should().Throw<FormatException>();
    }

    private static ValorDoPdf Ler(string escrito) => new LeitorDeValoresDoPdf(Encoding.Latin1.GetBytes(escrito), 0).LerValor();
}
