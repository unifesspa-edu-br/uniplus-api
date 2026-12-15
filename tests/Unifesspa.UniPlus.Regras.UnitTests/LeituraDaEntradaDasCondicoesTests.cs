namespace Unifesspa.UniPlus.Regras.UnitTests;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class LeituraDaEntradaDasCondicoesTests
{
    [Fact]
    public void LerEntrada_ListaVazia_RecusaNoCampoDasCondicoes()
    {
        (PredicadoDnf? Valor, IReadOnlyList<FieldError> Recusas) lido = LeituraDasCondicoesDoItem.LerEntrada([], "condicoes");
        lido.Valor.Should().BeNull();
        lido.Recusas.Should().ContainSingle(e => e.Field == "condicoes" && e.Error == LeituraDasCondicoesDoItem.AlternativasVazias);
    }

    public static readonly TheoryData<string, string?, string, string, string> Recusas = new()
    {
        { "dado", " ", "\"valor\"", "condicoes[0][0].dado", "CondicaoDnf.DadoObrigatorio" },
        { "operador", "INVALIDO", "\"valor\"", "condicoes[0][0].operador", "CondicaoDnf.OperadorInvalido" },
        { "valor", null, "undefined", "condicoes[0][0].valor", "CondicaoDnf.FormaIncoerenteComOperador" },
        { "valor", null, "null", "condicoes[0][0].valor", "uniplus.validacao.obrigatorio" },
        { "valor", null, "\"\\ud800\"", "condicoes[0][0].valor", "CondicaoDnf.FormaIncoerenteComOperador" },
        { "alternativa", null, "null", "condicoes[0]", "ClausulaDnf.ClausulaVazia" },
        { "condicao", null, "null", "condicoes[0][0]", "CondicaoDnf.DadoObrigatorio" },
    };

    [Theory]
    [MemberData(nameof(Recusas))]
    public void LerEntrada_FormaRecusada_IndicaCampoECodigo(string parte, string? entrada, string json, string campo, string codigo)
    {
        JsonElement valor = json == "undefined" ? default : JsonDocument.Parse(json).RootElement.Clone();
        CondicaoPrecondicaoInput condicao = new(parte == "dado" ? entrada! : "DADO", parte == "operador" ? entrada : "IGUAL", valor);
        IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput?>?> alternativas = parte == "alternativa" ? [[]] : [[parte == "condicao" ? null : condicao]];
        (PredicadoDnf? Valor, IReadOnlyList<FieldError> Recusas) lido = LeituraDasCondicoesDoItem.LerEntrada(alternativas, "condicoes");
        lido.Valor.Should().BeNull();
        lido.Recusas.Should().ContainSingle(e => e.Field == campo && e.Error.Code == codigo);
    }

    [Fact]
    public void LerEntrada_CondicaoValida_PreservaOsTresCampos()
    {
        (PredicadoDnf? Valor, IReadOnlyList<FieldError> Recusas) lido = LeituraDasCondicoesDoItem.LerEntrada([[new("DADO", "IGUAL", JsonSerializer.SerializeToElement("valor"))]], "condicoes");
        lido.Recusas.Should().BeEmpty();
        CondicaoDnf condicao = lido.Valor!.Clausulas.Single().Condicoes.Single();
        condicao.Dado.Should().Be("DADO");
        condicao.Operador.Should().Be(Operador.Igual);
        condicao.Valor.GetString().Should().Be("valor");
    }

    [Fact]
    public void Ler_DadoEmBrancoNoDocumento_MantemCodigoDoDado()
    {
        (PredicadoDnf? Valor, IReadOnlyList<FieldError> Recusas) lido = LeituraDasCondicoesDoItem.Ler([[new(" ", "IGUAL", JsonSerializer.SerializeToElement("valor"))]], "condicoes");
        lido.Recusas.Should().ContainSingle(e => e.Field == "condicoes[0][0].codigoDoDado" && e.Error.Code == "CondicaoDnf.DadoObrigatorio");
    }
}
