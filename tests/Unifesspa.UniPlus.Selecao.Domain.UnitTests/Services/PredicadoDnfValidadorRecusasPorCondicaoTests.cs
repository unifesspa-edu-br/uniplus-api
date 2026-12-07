namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class PredicadoDnfValidadorRecusasPorCondicaoTests
{
    private static readonly IReadOnlyDictionary<string, DescritorDadoCandidato> Vocabulario =
        new Dictionary<string, DescritorDadoCandidato>
        {
            ["DADO_BOOLEANO"] = DescritorDadoCandidato.Criar("DADO_BOOLEANO", TipoDominioDado.Booleano, null).Value!,
            ["DADO_NUMERICO"] = DescritorDadoCandidato.Criar("DADO_NUMERICO", TipoDominioDado.Numerico, null).Value!,
        };

    private static CondicaoDnf Condicao(string dado, Operador operador, string valor) =>
        CondicaoDnf.Criar(dado, operador, JsonSerializer.Deserialize<JsonElement>(valor)).Value!;

    private static PredicadoDnf Predicado() => PredicadoDnf.CriarDeCondicoesAgrupadas(
    [
        (0, Condicao("DADO_BOOLEANO", Operador.Igual, "true")),
        (0, Condicao("DADO_BOOLEANO", Operador.MaiorIgual, "1")),
        (1, Condicao("DADO_NUMERICO", Operador.Igual, "\"texto\"")),
    ]).Value!;

    [Fact]
    public void Validar_CondicoesRecusadasEmClausulasDistintas_DevolveTodasNaOrdem()
    {
        Result resultado = PredicadoDnfValidador.Validar(Predicado(), Vocabulario);

        resultado.Errors.Select(static erro => erro.Field).Should().Equal("[0][1].operador", "[1][0].valor");
    }

    [Fact]
    public void ConferirCondicoes_CondicoesRecusadas_InformaPosicaoCausaETipo()
    {
        IReadOnlyList<RecusaDaCondicao> recusas = PredicadoDnfValidador.ConferirCondicoes(Predicado(), Vocabulario);

        recusas.Select(static recusa => (recusa.Clausula, recusa.Condicao, recusa.NaCondicao.Field, recusa.NaCondicao.Origem, recusa.TipoEsperado))
            .Should().Equal((0, 1, "operador", "DADO_BOOLEANO", null), (1, 0, "valor", "DADO_NUMERICO=\"texto\"", TipoDeValorEsperado.NumeroInteiro));
    }

    [Fact]
    public void Validar_DoisDefeitosNaMesmaCondicao_DevolvePrimeiraRecusa()
    {
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, Condicao("DADO_BOOLEANO", Operador.MaiorIgual, "1"))]).Value!;

        FieldError recusa = PredicadoDnfValidador.Validar(predicado, Vocabulario).Errors.Should().ContainSingle().Which;
        recusa.Field.Should().Be("[0][0].operador");
        recusa.Error.Code.Should().Be("PredicadoDnf.OperadorIncompativelComDominio");
        recusa.Origem.Should().Be("DADO_BOOLEANO");
    }

    [Fact]
    public void ValidarComCausa_VariasCondicoesRecusadas_DevolveSomenteAPrimeira()
    {
        (Result resultado, string? causa, TipoDeValorEsperado? tipo) = PredicadoDnfValidador.ValidarComCausa(Predicado(), Vocabulario);

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("[0][1].operador");
        causa.Should().Be("DADO_BOOLEANO");
        tipo.Should().BeNull();
    }

    [Fact]
    public void Validar_UmaCondicaoRecusada_MantemDadosDaRecusa()
    {
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, Condicao("DADO_NUMERICO", Operador.Igual, "\"texto\""))]).Value!;

        (Result resultado, string? causa, TipoDeValorEsperado? tipo) = PredicadoDnfValidador.ValidarComCausa(predicado, Vocabulario);
        FieldError recusa = PredicadoDnfValidador.Validar(predicado, Vocabulario).Errors.Should().ContainSingle().Which;
        recusa.Field.Should().Be("[0][0].valor");
        recusa.Error.Code.Should().Be("PredicadoDnf.ValorIncompativelComTipo");
        recusa.Error.Message.Should().Be("O valor da condição sobre 'DADO_NUMERICO' deve ser um número JSON.");
        recusa.Should().Be(resultado.Errors.Single());
        causa.Should().Be("DADO_NUMERICO=\"texto\"");
        tipo.Should().Be(TipoDeValorEsperado.NumeroInteiro);
    }
}
