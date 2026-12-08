namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;
using Unifesspa.UniPlus.Regras.Entradas;

public sealed class ObrigatoriedadeComDuasCondicoesRecusadasTests
{
    [Theory]
    [InlineData("INVALIDO")]
    [InlineData("SEMPRE")]
    public void LerObrigatoriedade_DuasCondicoesETipoInvalidos_RecusaNaOrdem(string tipo)
    {
        RecusasDaLeituraDoModelo leitura = new();
        CondicaoPrecondicaoInput condicao = new("COR", "INVALIDO", JsonSerializer.SerializeToElement("AZUL"));

        leitura.LerObrigatoriedade(tipo, [[condicao, condicao]], "tipo", "predicado");

        leitura.Recusas.Select(static r => (r.Field, r.Error.Code)).Should().Equal(
            ("predicado[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("predicado[0][1].operador", "CondicaoDnf.OperadorInvalido"),
            ("tipo", "ModeloFormulario.ObrigatoriedadeInvalida"));
    }

    [Theory]
    [InlineData("QUANDO", true, "predicado[0][0].operador", "CondicaoDnf.OperadorInvalido", "O operador da condição não é reconhecido. Os operadores aceitos são IGUAL, ALGUM_DE, MAIOR_IGUAL, MENOR_IGUAL, DIFERENTE, NENHUM_DE.")]
    [InlineData("INVALIDO", false, "tipo", "ModeloFormulario.ObrigatoriedadeInvalida", "A obrigatoriedade é SEMPRE ou NUNCA, sem predicado, ou QUANDO, com predicado.")]
    public void LerObrigatoriedade_UmaRecusa_MantemCampoCodigoEMensagem(string tipo, bool condicaoInvalida, string campo, string codigo, string mensagem)
    {
        RecusasDaLeituraDoModelo leitura = new();
        CondicaoPrecondicaoInput condicao = new("COR", "INVALIDO", JsonSerializer.SerializeToElement("AZUL"));
        leitura.LerObrigatoriedade(tipo, condicaoInvalida ? [[condicao]] : null, "tipo", "predicado");

        leitura.Recusas.Select(static r => (r.Field, r.Error.Code, r.Error.Message)).Should().Equal((campo, codigo, mensagem));
    }
}
