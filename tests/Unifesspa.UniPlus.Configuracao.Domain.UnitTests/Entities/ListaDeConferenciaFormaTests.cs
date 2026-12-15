namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;

public sealed class ListaDeConferenciaFormaTests
{
    [Fact]
    public void Criar_ItemNulo_RecusaEContinua()
    {
        Result<ListaDeConferencia> resultado = ListaDeConferencia.Criar("LISTA", "Lista", null, [null!, new("a", "")]);
        resultado.Errors.Select(e => e.Field).Should().Equal("itens[0]", "itens[1].texto");
    }

    [Fact]
    public void Criar_AlternativaNula_RecusaEContinua()
    {
        Result<ListaDeConferencia> resultado = ListaDeConferencia.Criar("LISTA", "Lista", null, [new("a", "A", [null!]), new("b", "")]);
        resultado.Errors.Select(e => e.Field).Should().Equal("itens[0].condicoes[0]", "itens[1].texto");
    }

    [Fact]
    public void Criar_ComparacaoNula_RecusaEContinua()
    {
        Result<ListaDeConferencia> resultado = ListaDeConferencia.Criar("LISTA", "Lista", null, [new("a", "A", [[null!]]), new("b", "")]);
        resultado.Errors.Select(e => e.Field).Should().Equal("itens[0].condicoes[0][0]", "itens[1].texto");
    }

    [Fact]
    public void Criar_FormaEChaveRepetida_OrdenaPorFamiliaEPosicao()
    {
        Result<ListaDeConferencia> resultado = ListaDeConferencia.Criar("LISTA", "Lista", null, [new("a", "A", [[]]), new("a", "B"), new("c", "")]);
        resultado.Errors.Select(e => e.Field).Should().Equal("itens[0].condicoes[0]", "itens[2].texto", "itens[1].chave");
    }

    [Fact]
    public void Criar_ValorEComparacaoRecusados_OrdenaPelaPosicao()
    {
        JsonElement valor = JsonSerializer.SerializeToElement("ficcao\0");
        Result<ListaDeConferencia> resultado = ListaDeConferencia.Criar("LISTA", "Lista", null,
            [new("a", "A", [[new("DADO", "IGUAL", valor), null!]])]);
        resultado.Errors.Select(e => e.Field).Should().Equal("itens[0].condicoes[0][0].valor", "itens[0].condicoes[0][1]");
    }

    [Fact]
    public void Criar_TextosNaoGravaveis_RecusaCadaCampo()
    {
        JsonElement valor = JsonSerializer.SerializeToElement("ficcao\0valor");
        Result<ListaDeConferencia> resultado = ListaDeConferencia.Criar("LISTA", "nome\0", "descricao\0", [new("a", "texto\0", [[new CondicaoSobreDadoNoDocumento("DADO", "IGUAL", valor)]])]);
        resultado.Errors.Where(e => e.Error.Code == ListaDeConferenciaErrorCodes.TextoNaoGravavel).Select(e => e.Field)
            .Should().Equal("nome", "descricao", "itens[0].texto", "itens[0].condicoes[0][0].valor");
    }
}
