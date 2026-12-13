namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>A forma de abertura do recurso é copiada como foi escrita, na regra de recurso da fase e no recurso da etapa; ausente fica nula, sem decidir se o código é aceito.</summary>
public sealed class FormaDeAberturaDoRecursoDoDocumentoLidaTests
{
    private const string Prazo = """
        "regraCodigo": "PRAZO-ANCORADO", "regraVersao": "v1", "prazoValor": 2, "prazoUnidade": "DIAS_UTEIS", "admiteInstanciaSuperior": false
        """;

    private static string? DaFase(string complemento) => DeclaracoesDoDocumentoLidas.De(JsonNode.Parse(
        $$"""{ "cronograma": { "fases": [ { "chave": "analise", "tipoFaseCodigo": "ANALISE", "regraRecurso": { {{Prazo}}{{complemento}} } } ] } }""")!.AsObject())
        .Fases.Single().RegraDeRecurso!.Parametros.FormaDeAberturaDoRecurso;

    private static string? DaEtapa(string complemento) => EtapasDoDocumentoLidas.De(JsonNode.Parse(
        $$"""[ { "chave": "prova", "recursos": [ { {{Prazo}}{{complemento}} } ] } ]"""))
        .Single().Recursos.Single().Regra.Parametros.FormaDeAberturaDoRecurso;

    [Fact(DisplayName = "A forma da fase e a da etapa são copiadas como foram escritas")]
    public void Forma_CopiadaComoEscrita()
    {
        DaFase(""", "formaDeAberturaDoRecurso": "RESULTADO_PRELIMINAR_CONSOLIDADO" """).Should().Be("RESULTADO_PRELIMINAR_CONSOLIDADO");
        DaEtapa(""", "formaDeAberturaDoRecurso": "RESULTADO_PRELIMINAR_CONSOLIDADO" """).Should().Be("RESULTADO_PRELIMINAR_CONSOLIDADO");
    }

    [Fact(DisplayName = "O código que o domínio não reconhece, como o resultado por banca, é copiado sem exceção, para o domínio recusar")]
    public void CodigoDesconhecido_CopiadoParaODominioRecusar()
    {
        DaFase(""", "formaDeAberturaDoRecurso": "RESULTADO_POR_BANCA" """).Should().Be("RESULTADO_POR_BANCA");
        DaEtapa(""", "formaDeAberturaDoRecurso": "RESULTADO_POR_BANCA" """).Should().Be("RESULTADO_POR_BANCA");
    }

    [Fact(DisplayName = "A forma ausente na fase e na etapa fica nula")]
    public void Ausente_FicaNula()
    {
        DaFase(string.Empty).Should().BeNull();
        DaEtapa(string.Empty).Should().BeNull();
    }

    [Fact(DisplayName = "O rótulo escrito ao lado do código é ignorado")]
    public void Rotulo_Ignorado()
    {
        DaFase(""", "formaDeAberturaDoRecurso": "RESULTADO_PRELIMINAR_CONSOLIDADO", "formaDeAberturaDoRecursoRotulo": "Texto ignorado" """)
            .Should().Be("RESULTADO_PRELIMINAR_CONSOLIDADO");
    }
}
