namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

/// <summary>
/// A fase e a etapa não declaram mais a promessa de parecer individual. O documento de configuração que ainda traz o campo é
/// recusado como campo desconhecido, no caminho do campo, e os exemplos publicados validam sem ele.
/// </summary>
public sealed class ParecerIndividualForaDoDocumentoDaConfiguracaoTests
{
    private const string CampoRetirado = "emiteParecerIndividual";
    private const string MensagemDoCampoDesconhecido = "O campo não existe neste formato de documento.";

    private static readonly EsquemaDoDocumentoDaConfiguracao Esquema = new();

    [Fact(DisplayName = "A promessa de parecer individual na fase é recusada como campo desconhecido, no caminho do campo")]
    public void FaseComOCampo_RecusaComoCampoDesconhecido() =>
        Causas($$"""
            "cronograma": { "fases": [ { "chave": "fase_resultado", "tipoFaseCodigo": "RESULTADO", "{{CampoRetirado}}": true } ] }
            """).Should().Equal(
                ($"/cronograma/fases/0/{CampoRetirado}", DocumentoDaConfiguracaoErrorCodes.CampoDesconhecido, MensagemDoCampoDesconhecido));

    [Fact(DisplayName = "A promessa de parecer individual na etapa é recusada como campo desconhecido, no caminho do campo")]
    public void EtapaComOCampo_RecusaComoCampoDesconhecido() =>
        Causas($$"""
            "etapas": [ { "chave": "etapa_1", "{{CampoRetirado}}": false } ]
            """).Should().Equal(
                ($"/etapas/0/{CampoRetirado}", DocumentoDaConfiguracaoErrorCodes.CampoDesconhecido, MensagemDoCampoDesconhecido));

    [Theory(DisplayName = "O exemplo publicado não traz a promessa de parecer individual e valida contra o esquema")]
    [MemberData(nameof(ExemplosDoContrato.Arquivos), MemberType = typeof(ExemplosDoContrato))]
    public void ExemploPublicado_SemOCampo_Valida(string arquivo)
    {
        string exemplo = ExemplosDoContrato.Ler(arquivo);

        exemplo.Should().NotContain($"\"{CampoRetirado}\"");
        Esquema.Avaliar(JsonNode.Parse(exemplo)!.AsObject()).Should().BeEmpty();
    }

    private static IEnumerable<(string? Campo, string Codigo, string Mensagem)> Causas(string resto) =>
        Esquema.Avaliar(JsonNode.Parse($$"""{ "formato": "uniplus.selecao.configuracao", "versaoFormato": 1, {{resto}} }""")!.AsObject())
            .Select(static (FieldError causa) => (causa.Field, causa.Error.Code, causa.Error.Message));
}
