namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;

using static Unifesspa.UniPlus.Regras.UnitTests.Formularios.PortavelDeTeste;

public sealed class ObrigatoriedadeComDuasCondicoesRecusadasTests
{
    private const string MensagemDaCondicao = "O operador da condição não é reconhecido. Os operadores aceitos são IGUAL, ALGUM_DE, MAIOR_IGUAL, MENOR_IGUAL, DIFERENTE, NENHUM_DE.";

    private const string MensagemDoTipo = "A obrigatoriedade é SEMPRE ou NUNCA sem predicado, ou QUANDO com ele.";

    [Fact]
    public void ParaDefinicao_DuasCondicoesETipoInvalidos_RecusaNaOrdem()
    {
        CondicaoPrecondicaoInput condicao = new("COR", "INVALIDO", JsonSerializer.SerializeToElement(true));
        ObrigatoriedadeInput obrigatoriedade = new("INVALIDO", [[condicao, condicao]]);
        FormularioPortavel formulario = Formulario(ItemComRegras(new RegrasDoCampoInput(obrigatoriedade, null, [], null)));

        formulario.ParaDefinicao().Errors.Select(static r => (r.Field, r.Error.Code)).Should().Equal(
            ("paginas[0].itens[0].regras.obrigatoriedade.predicado[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("paginas[0].itens[0].regras.obrigatoriedade.predicado[0][1].operador", "CondicaoDnf.OperadorInvalido"),
            ("paginas[0].itens[0].regras.obrigatoriedade", "FormularioPortavel.ObrigatoriedadeInvalida"));
    }

    [Theory]
    [InlineData("QUANDO", true, "paginas[0].itens[0].regras.obrigatoriedade.predicado[0][0].operador", "CondicaoDnf.OperadorInvalido", MensagemDaCondicao)]
    [InlineData("INVALIDO", false, "paginas[0].itens[0].regras.obrigatoriedade", "FormularioPortavel.ObrigatoriedadeInvalida", MensagemDoTipo)]
    public void ParaDefinicao_UmProblema_MantemRecusa(string tipo, bool condicaoInvalida, string campo, string codigo, string mensagem)
    {
        CondicaoPrecondicaoInput condicao = new("COR", "INVALIDO", JsonSerializer.SerializeToElement(true));
        ObrigatoriedadeInput obrigatoriedade = new(tipo, condicaoInvalida ? [[condicao]] : null);
        FormularioPortavel formulario = Formulario(ItemComRegras(new RegrasDoCampoInput(obrigatoriedade, null, [], null)));

        formulario.ParaDefinicao().Errors.Select(static r => (r.Field, r.Error.Code, r.Error.Message)).Should().Equal((campo, codigo, mensagem));
    }

    [Theory]
    [InlineData("SEMPRE", false, true)]
    [InlineData("NUNCA", false, true)]
    [InlineData("QUANDO", true, true)]
    [InlineData("QUANDO", false, false)]
    [InlineData("SEMPRE", true, false)]
    [InlineData("INVALIDO", true, false)]
    public void ObrigatoriedadeTemFormaValida_TipoEPresenca_ConfereCombinacao(string tipo, bool enviado, bool esperada)
    {
        EntradaDeRegras.ObrigatoriedadeTemFormaValida(tipo, enviado).Should().Be(esperada);
    }
}
