namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;

public sealed class ListaDeConferenciaVarreduraTests
{
    private const string Texto = ListaDeConferenciaErrorCodes.TextoNaoGravavel;
    private const string Forma = "CondicaoDnf.FormaIncoerenteComOperador";
    private const string Valor = "itens[0].condicoes[0][0].valor";

    public static readonly TheoryData<string, string?, string?, string?> Casos = new()
    {
        { "codigo", null, "codigo", ListaDeConferenciaErrorCodes.CodigoObrigatorio },
        { "codigo", "", "codigo", ListaDeConferenciaErrorCodes.CodigoObrigatorio },
        { "codigo", " ", "codigo", ListaDeConferenciaErrorCodes.CodigoObrigatorio },
        { "codigo", "A\n", "codigo", ListaDeConferenciaErrorCodes.CodigoFormatoInvalido },
        { "codigo", "A\0", "codigo", ListaDeConferenciaErrorCodes.CodigoFormatoInvalido },
        { "codigo", "SURROGATE", "codigo", ListaDeConferenciaErrorCodes.CodigoFormatoInvalido },
        { "codigo", new string('A', 61), "codigo", ListaDeConferenciaErrorCodes.CodigoFormatoInvalido },
        { "nome", null, "nome", ListaDeConferenciaErrorCodes.NomeObrigatorio },
        { "nome", "", "nome", ListaDeConferenciaErrorCodes.NomeObrigatorio },
        { "nome", " ", "nome", ListaDeConferenciaErrorCodes.NomeObrigatorio },
        { "nome", "A\nB", null, null },
        { "nome", "A\0", "nome", Texto },
        { "nome", "SURROGATE", "nome", Texto },
        { "nome", new string('A', 201), "nome", ListaDeConferenciaErrorCodes.NomeTamanho },
        { "descricao", null, null, null },
        { "descricao", "", null, null },
        { "descricao", " ", null, null },
        { "descricao", "A\nB", null, null },
        { "descricao", "A\0", "descricao", Texto },
        { "descricao", "SURROGATE", "descricao", Texto },
        { "descricao", new string('A', 1001), "descricao", ListaDeConferenciaErrorCodes.DescricaoTamanho },
        { "itens", "vazio", null, null },
        { "itens", "nulo", "itens[0]", ListaDeConferenciaErrorCodes.ItemVazio },
        { "chave", null, "itens[0].chave", "ChaveLocal.Invalida" },
        { "chave", "", "itens[0].chave", "ChaveLocal.Invalida" },
        { "chave", " ", "itens[0].chave", "ChaveLocal.Invalida" },
        { "chave", "a\n", "itens[0].chave", "ChaveLocal.Invalida" },
        { "chave", "a\0", "itens[0].chave", "ChaveLocal.Invalida" },
        { "chave", "SURROGATE", "itens[0].chave", "ChaveLocal.Invalida" },
        { "chave", new string('a', 65), "itens[0].chave", "ChaveLocal.Invalida" },
        { "texto", null, "itens[0].texto", ListaDeConferenciaErrorCodes.TextoObrigatorio },
        { "texto", "", "itens[0].texto", ListaDeConferenciaErrorCodes.TextoObrigatorio },
        { "texto", " ", "itens[0].texto", ListaDeConferenciaErrorCodes.TextoObrigatorio },
        { "texto", "A\nB", null, null },
        { "texto", "A\0", "itens[0].texto", Texto },
        { "texto", "SURROGATE", "itens[0].texto", Texto },
        { "texto", new string('A', 501), "itens[0].texto", ListaDeConferenciaErrorCodes.TextoTamanho },
        { "condicoes", null, null, null },
        { "condicoes", "vazio", "itens[0].condicoes", "ClausulaDnf.ClausulaVazia" },
        { "alternativa", null, "itens[0].condicoes[0]", "ClausulaDnf.ClausulaVazia" },
        { "alternativa", "vazio", "itens[0].condicoes[0]", "ClausulaDnf.ClausulaVazia" },
        { "comparacao", null, "itens[0].condicoes[0][0]", "CondicaoDnf.DadoObrigatorio" },
        { "dado", null, "itens[0].condicoes[0][0].dado", "CondicaoDnf.DadoObrigatorio" },
        { "dado", "", "itens[0].condicoes[0][0].dado", "CondicaoDnf.DadoObrigatorio" },
        { "dado", " ", "itens[0].condicoes[0][0].dado", "CondicaoDnf.DadoObrigatorio" },
        { "dado", "A\nB", null, null },
        { "dado", "A\0", null, null },
        { "dado", "SURROGATE", null, null },
        { "dado", new string('A', 1001), null, null },
        { "operador", null, "itens[0].condicoes[0][0].operador", "CondicaoDnf.OperadorInvalido" },
        { "operador", "", "itens[0].condicoes[0][0].operador", "CondicaoDnf.OperadorInvalido" },
        { "operador", " ", "itens[0].condicoes[0][0].operador", "CondicaoDnf.OperadorInvalido" },
        { "operador", "A\nB", "itens[0].condicoes[0][0].operador", "CondicaoDnf.OperadorInvalido" },
        { "operador", "A\0", "itens[0].condicoes[0][0].operador", "CondicaoDnf.OperadorInvalido" },
        { "operador", "SURROGATE", "itens[0].condicoes[0][0].operador", "CondicaoDnf.OperadorInvalido" },
        { "operador", new string('A', 1001), "itens[0].condicoes[0][0].operador", "CondicaoDnf.OperadorInvalido" },
        { "valor", "null", Valor, "uniplus.validacao.obrigatorio" },
        { "valor", "\"\"", Valor, Forma },
        { "valor", "\" \"", Valor, Forma },
        { "valor", "\"a\\nb\"", null, null },
        { "valor", "\"a\\u0000\"", Valor, Texto },
        { "valor", "\"\\ud800\"", Valor, Texto },
        { "valor", "9223372036854775808", Valor, Forma },
        { "valor", "1.5", Valor, Forma },
        { "valor", JsonSerializer.Serialize(new string('a', 1500)), null, null },
        { "lista", "[]", null, null },
        { "lista", "[null]", Valor, Forma },
        { "lista", "[\"\"]", Valor, Forma },
        { "lista", "[\" \" ]", Valor, Forma },
        { "lista", "[\"a\\nb\"]", null, null },
        { "lista", "[\"a\\u0000\"]", Valor, Texto },
        { "lista", "[\"\\udc00\"]", Valor, Texto },
        { "lista", JsonSerializer.Serialize(new[] { new string('a', 1500) }), null, null },
    };

    [Theory]
    [MemberData(nameof(Casos))]
    public void Conferir_EntradaVariada_AcumulaRecusas(string parte, string? entrada, string? campo, string? codigo)
    {
        entrada = entrada == "SURROGATE" ? "\ud800" : entrada;
        List<FieldError> erros = Conferir(parte, entrada);
        string campoIndependente = parte == "itens" && entrada == "vazio" ? "nome" : "itens[1].texto";
        string codigoIndependente = campoIndependente == "nome" ? ListaDeConferenciaErrorCodes.NomeObrigatorio : ListaDeConferenciaErrorCodes.TextoObrigatorio;
        erros.Should().Contain(e => e.Field == campoIndependente && e.Error.Code == codigoIndependente);
        if (campo is not null) erros.Should().Contain(e => e.Field == campo && e.Error.Code == codigo);
        string?[] esperados = campo is null ? [campoIndependente] : [campo, campoIndependente];
        erros.Select(e => e.Field).Should().BeEquivalentTo(esperados, opcoes => opcoes.WithStrictOrdering());
    }

    [Theory]
    [InlineData("valor", "null", "valor", "uniplus.validacao.obrigatorio")]
    [InlineData("operador", "INVALIDO", "operador", "CondicaoDnf.OperadorInvalido")]
    [InlineData("dado", "", "dado", "CondicaoDnf.DadoObrigatorio")]
    public void Conferir_RecusasEmDoisItens_PreservaOrdem(string parte, string entrada, string campo, string codigo)
    {
        ItemDaListaDeclarado primeiro = new("", "", Condicoes(parte, entrada));
        List<FieldError> erros = ListaDeConferencia.Conferir("LISTA", "Lista", null, [primeiro, new("b", "")], true);
        string condicao = $"itens[0].condicoes[0][0].{campo}";
        erros.Should().Contain(e => e.Field == condicao && e.Error.Code == codigo);
        erros.Should().Contain(e => e.Field == "itens[0].chave" && e.Error.Code == "ChaveLocal.Invalida");
        erros.Should().Contain(e => e.Field == "itens[0].texto" && e.Error.Code == ListaDeConferenciaErrorCodes.TextoObrigatorio);
        erros.Should().Contain(e => e.Field == "itens[1].texto" && e.Error.Code == ListaDeConferenciaErrorCodes.TextoObrigatorio);
        string[] esperados = ["itens[0].chave", "itens[0].texto", condicao, "itens[1].texto"];
        erros.Select(e => e.Field).Should().BeEquivalentTo(esperados, opcoes => opcoes.WithStrictOrdering());
    }

    private static List<FieldError> Conferir(string parte, string? entrada)
    {
        string? codigo = parte == "codigo" ? entrada : "LISTA";
        string? nome = parte == "nome" ? entrada : parte == "itens" && entrada == "vazio" ? "" : "Lista";
        string? descricao = parte == "descricao" ? entrada : null;
        ItemDaListaDeclarado? primeiro = Item(parte, entrada);
        IReadOnlyList<ItemDaListaDeclarado> itens = parte == "itens" && entrada == "vazio"
            ? [] : [primeiro!, new("b", "")];
        return ListaDeConferencia.Conferir(codigo, nome, descricao, itens, true);
    }

    private static ItemDaListaDeclarado? Item(string parte, string? entrada)
    {
        if (parte == "itens" && entrada == "nulo") return null;
        string? chave = parte == "chave" ? entrada : "a";
        string? texto = parte == "texto" ? entrada : "A";
        return new(chave, texto, Condicoes(parte, entrada));
    }

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? Condicoes(string parte, string? entrada)
    {
        if (parte == "condicoes") return entrada is null ? null : [];
        if (parte == "alternativa") return entrada is null ? [null!] : [[]];
        if (parte == "comparacao") return [[null!]];
        if (parte is not ("dado" or "operador" or "valor" or "lista")) return null;
        string? dado = parte == "dado" ? entrada : "DADO";
        string? operador = parte == "operador" ? entrada : parte == "lista" ? "ALGUM_DE" : "IGUAL";
        JsonElement valor = JsonDocument.Parse(parte is "valor" or "lista" ? entrada! : "\"A\"").RootElement.Clone();
        return [[new(dado!, operador, valor)]];
    }
}
