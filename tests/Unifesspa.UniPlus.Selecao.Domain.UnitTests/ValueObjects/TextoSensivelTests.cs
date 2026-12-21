namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using System.Text;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class TextoSensivelTests
{
    [Fact]
    public void Criar_ComQuinhentosCaracteres_Aceita()
    {
        string texto = new('a', 500);
        TextoSensivel.Criar(texto).ParaBytes().Should().Equal(Encoding.UTF8.GetBytes(texto));
    }

    [Fact]
    public void Criar_ComQuinhentosEUmCaracteres_Recusa()
    {
        Action criar = () => TextoSensivel.Criar(new string('a', 501));
        criar.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Criar_ComTextoAusente_Recusa(string? texto)
    {
        Action criar = () => TextoSensivel.Criar(texto);
        criar.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Criar_ComCaractereNulo_Recusa()
    {
        Action criar = () => TextoSensivel.Criar("texto\0reservado");
        criar.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Criar_ComEspacosNasPontas_RemoveEspacos()
    {
        TextoSensivel.Criar("  texto  ").ParaBytes().Should().Equal(Encoding.UTF8.GetBytes("texto"));
    }

    [Fact]
    public void ParaBytes_ComAcento_UsaUtfOito()
    {
        TextoSensivel.Criar("ação").ParaBytes().Should().Equal(0x61, 0xc3, 0xa7, 0xc3, 0xa3, 0x6f);
    }

    [Fact]
    public void ParaTexto_ComEspacosNasPontas_DevolveTextoAparado()
    {
        TextoSensivel.Criar("  texto fictício  ").ParaTexto().Should().Be("texto fictício");
    }

    [Fact]
    public void ToString_ComTexto_NaoRevelaConteudo()
    {
        TextoSensivel.Criar("conteudo reservado").ToString().Should().Be(nameof(TextoSensivel));
    }

    [Fact]
    public void Criar_ComTextoLongo_NaoRevelaConteudoNaExcecao()
    {
        string texto = new('x', 501);
        Action criar = () => TextoSensivel.Criar(texto);
        ArgumentException excecao = criar.Should().Throw<ArgumentException>().Which;
        excecao.ParamName.Should().Be("texto");
        excecao.Message.Should().NotContain(texto);
    }
    [Fact]
    public void DeBytes_ComTextoValido_ReconstroiTextoAparado()
    {
        TextoSensivel.DeBytes(Encoding.UTF8.GetBytes("  ação  ")).ParaBytes().Should().Equal(Encoding.UTF8.GetBytes("ação"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("texto\0reservado")]
    public void DeBytes_ComTextoInvalido_Recusa(string texto)
    {
        Action reconstruir = () => TextoSensivel.DeBytes(Encoding.UTF8.GetBytes(texto));
        reconstruir.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void DeBytes_ComMaisDeQuinhentosCaracteres_Recusa()
    {
        Action reconstruir = () => TextoSensivel.DeBytes(Encoding.UTF8.GetBytes(new string('a', 501)));
        reconstruir.Should().Throw<ArgumentException>();
    }
}
