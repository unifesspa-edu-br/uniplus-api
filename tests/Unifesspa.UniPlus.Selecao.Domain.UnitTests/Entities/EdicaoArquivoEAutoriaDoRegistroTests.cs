namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class EdicaoArquivoEAutoriaDoRegistroTests
{
    private static readonly string Hash = new('a', 64);
    private static readonly Guid Id = Guid.Parse("00000000-0000-0000-0000-000000000001");

    [Fact]
    public void Validar_ProcessoVazio_Recusa() =>
        ((Action)(() => new EdicaoDoEnemDaEtapa(Guid.Empty, Id, "1").ToString())).Should().Throw<ArgumentOutOfRangeException>();

    [Fact]
    public void Validar_EtapaVazia_Recusa() =>
        ((Action)(() => new EdicaoDoEnemDaEtapa(Id, Guid.Empty, "1").ToString())).Should().Throw<ArgumentOutOfRangeException>();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Validar_EdicaoEmBranco_Recusa(string? valor) =>
        ((Action)(() => new EdicaoDoEnemDaEtapa(Id, Id, valor!).ToString())).Should().Throw<ArgumentException>();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Validar_CodigoDoLeiauteEmBranco_Recusa(string? valor) =>
        ((Action)(() => new ArquivoDeRetornoImportado(valor!, "1", Hash, Hash).ToString())).Should().Throw<ArgumentException>();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Validar_VersaoDoLeiauteEmBranco_Recusa(string? valor) =>
        ((Action)(() => new ArquivoDeRetornoImportado("1", valor!, Hash, Hash).ToString())).Should().Throw<ArgumentException>();

    [Theory]
    [InlineData(63, 'a')]
    [InlineData(65, 'a')]
    [InlineData(64, 'A')]
    [InlineData(64, 'g')]
    public void Validar_HashDoLeiauteInvalido_Recusa(int tamanho, char caractere) =>
        ((Action)(() => new ArquivoDeRetornoImportado("1", "1", new string(caractere, tamanho), Hash).ToString())).Should().Throw<ArgumentException>();

    [Theory]
    [InlineData(63, 'a')]
    [InlineData(65, 'a')]
    [InlineData(64, 'A')]
    [InlineData(64, 'g')]
    public void Validar_HashDoArquivoInvalido_Recusa(int tamanho, char caractere) =>
        ((Action)(() => new ArquivoDeRetornoImportado("1", "1", Hash, new string(caractere, tamanho)).ToString())).Should().Throw<ArgumentException>();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Validar_AutorEmBranco_Recusa(string? valor) =>
        ((Action)(() => new AutoriaDoRegistro(valor!, null, default).ToString())).Should().Throw<ArgumentException>();

    [Theory]
    [InlineData("  Nome fictício  ", "Nome fictício")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void Autoria_NomeComEspacosOuEmBranco_Normaliza(string? nome, string? esperado) =>
        new AutoriaDoRegistro("conta", nome, default).RegistradoPorNome.Should().Be(esperado);

    [Fact]
    public void Validar_ValoresNaBorda_Aceita()
    {
        Action validar = () =>
        {
            new EdicaoDoEnemDaEtapa(Id, Id, "1").ToString();
            new ArquivoDeRetornoImportado("1", "1", new string('0', 64), new string('f', 64)).ToString();
            new AutoriaDoRegistro("1", null, default).ToString();
        };
        validar.Should().NotThrow();
    }
}
