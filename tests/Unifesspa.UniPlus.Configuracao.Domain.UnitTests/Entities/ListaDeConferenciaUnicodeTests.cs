namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ListaDeConferenciaUnicodeTests
{
    [Fact]
    public void Criar_NomeVazioEDescricaoNaoGravavel_OrdenaCampos()
    {
        Result<ListaDeConferencia> resultado = ListaDeConferencia.Criar("LISTA", "", "\0", []);
        resultado.Errors.Select(e => e.Field).Should().Equal("nome", "descricao");
    }

    [Fact]
    public void Criar_NomeNaoGravavelEDescricaoLonga_OrdenaCampos()
    {
        Result<ListaDeConferencia> resultado = ListaDeConferencia.Criar("LISTA", "\0", new string('a', 1001), []);
        resultado.Errors.Select(e => e.Field).Should().Equal("nome", "descricao");
    }

    [Theory]
    [InlineData("\"\\ud800\"", "IGUAL")]
    [InlineData("[\"\\udc00\"]", "ALGUM_DE")]
    public void Criar_ValorComSubstitutoSolto_RecusaEContinua(string json, string operador)
    {
        using JsonDocument documento = JsonDocument.Parse(json);
        Result<ListaDeConferencia> resultado = ListaDeConferencia.Criar("LISTA", "Lista", null,
            [new("a", "A", [[new("DADO", operador, documento.RootElement)]]), new("b", "")]);
        resultado.Errors.Should().Contain(e => e.Field == "itens[0].condicoes[0][0].valor" && e.Error.Code == ListaDeConferenciaErrorCodes.TextoNaoGravavel);
        resultado.Errors.Should().Contain(e => e.Field == "itens[1].texto");
    }
}
