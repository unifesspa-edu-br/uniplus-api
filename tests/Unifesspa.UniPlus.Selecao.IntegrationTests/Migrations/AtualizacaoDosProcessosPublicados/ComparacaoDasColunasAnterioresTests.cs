namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using AwesomeAssertions;

[Trait("Category", "Integration")]
public sealed class ComparacaoDasColunasAnterioresTests
{
    private const string Antes = """{"id": 1, "situacao": "ENVIADA"}""";

    [Fact(DisplayName = "Coluna nova e vazia não é diferença")]
    public void Comparar_ColunaNovaVazia_Iguais()
    {
        ComparacaoDasColunasAnteriores comparacao = new([Antes], ["""{"id": 1, "nova": null, "situacao": "ENVIADA"}"""]);

        comparacao.Depois.Should().Equal(comparacao.Antes);
        comparacao.ColunasNovasPreenchidas().Should().BeEmpty();
    }

    [Theory(DisplayName = "Valor antigo alterado, coluna antiga ausente ou linha a menos ou a mais é diferença")]
    [InlineData("""{"id": 1, "situacao": "CANCELADA"}""")]
    [InlineData("""{"id": 1, "situacao": null}""")]
    [InlineData("""{"id": 1}""")]
    [InlineData("""{"id": 1, "estado": "ENVIADA"}""")]
    [InlineData]
    [InlineData("""{"id": 1, "situacao": "ENVIADA"}""", """{"id": 2, "situacao": "ENVIADA"}""")]
    public void Comparar_DadoAnteriorMudado_Diferentes(params string[] depois)
    {
        ComparacaoDasColunasAnteriores comparacao = new([Antes], depois);

        comparacao.Depois.Should().NotEqual(comparacao.Antes);
    }

    [Fact(DisplayName = "Coluna nova preenchida em linha já existente é apontada")]
    public void Comparar_ColunaNovaPreenchida_Apontada()
    {
        ComparacaoDasColunasAnteriores comparacao = new([Antes], ["""{"id": 1, "nova": false, "situacao": "ENVIADA"}"""]);

        comparacao.ColunasNovasPreenchidas().Should().Equal("nova");
    }
}
