namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

public sealed class ChavesDasBancasNoDocumentoTests
{
    [Fact]
    public void Normalizar_ChavesDeBancasRepetidas_ApontaASegundaBanca()
    {
        JsonObject documento = JsonNode.Parse("""{ "etapas": [ { "chave": "etapa", "bancas": [ { "chave": "banca" }, { "chave": "banca" } ] } ] }""")!.AsObject();

        IReadOnlyList<FieldError> causas = new NormalizacaoDoDocumento(FormaDeTeste.Documento()).Normalizar(documento);

        causas.Select(static causa => causa.Field).Should().Contain("/etapas/0/bancas/1/chave");
    }
}
