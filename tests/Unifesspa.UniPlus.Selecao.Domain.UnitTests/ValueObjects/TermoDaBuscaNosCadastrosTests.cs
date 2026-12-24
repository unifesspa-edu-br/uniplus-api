namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class TermoDaBuscaNosCadastrosTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("  ab  ", false)]
    [InlineData("abc", true)]
    [InlineData("  123  ", true)]
    public void Criar_ExigeAoMenosTresCaracteresSemOsEspacosDasPontas(string? digitado, bool aceito)
    {
        Result<TermoDaBuscaNosCadastros> termo = TermoDaBuscaNosCadastros.Criar(digitado);

        termo.IsSuccess.Should().Be(aceito);
        if (!aceito) termo.Error!.Code.Should().Be(AvaliacaoDaConvocacaoErrorCodes.TermoDaBuscaInvalido);
    }

    [Theory]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void Criar_AceitaAteCemCaracteres(int comprimento, bool aceito) =>
        TermoDaBuscaNosCadastros.Criar($"  {new string('a', comprimento)}  ").IsSuccess.Should().Be(aceito);

    [Theory]
    [InlineData(" 2027000 ", "2027000")]
    [InlineData("001", "001")]
    [InlineData("Kevin 2027", "kevin 2027")]
    [InlineData("Kevin Carvalho", null)]
    public void TrechoDoNumero_SoExisteQuandoHaAlgarismo(string digitado, string? trecho) =>
        TermoDaBuscaNosCadastros.Criar(digitado).Value!.TrechoDoNumero.Should().Be(trecho);

    [Theory]
    [InlineData("kevin", true)]
    [InlineData("carvalho kevin", true)]
    [InlineData("  ANDERSON    carva ", true)]
    [InlineData("kevin drumond", false)]
    public void ApareceNoNome_ExigeCadaPalavraEmQualquerOrdem(string digitado, bool aparece) =>
        TermoDaBuscaNosCadastros.Criar(digitado).Value!.ApareceNoNome("Kevin Anderson Carvalho").Should().Be(aparece);

    [Theory]
    [InlineData("conceicao", "Fernanda Conceição")]
    [InlineData("CONCEIÇÃO", "Fernanda Conceicao")]
    public void ApareceNoNome_IgnoraAcentoEMaiuscula(string digitado, string nome) =>
        TermoDaBuscaNosCadastros.Criar(digitado).Value!.ApareceNoNome(nome).Should().BeTrue();

    [Fact]
    public void ToString_NaoImprimeOTextoProcurado() =>
        TermoDaBuscaNosCadastros.Criar("Kevin Carvalho").Value!.ToString().Should().Be(nameof(TermoDaBuscaNosCadastros));
}
