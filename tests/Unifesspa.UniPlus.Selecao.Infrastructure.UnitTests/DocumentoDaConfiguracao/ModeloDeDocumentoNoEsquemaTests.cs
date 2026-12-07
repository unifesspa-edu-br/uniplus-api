namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class ModeloDeDocumentoNoEsquemaTests
{
    [Theory]
    [InlineData("\"modeloId\": \"0198a000-0000-7000-8000-000000000001\"")]
    [InlineData("\"modelo\": { \"nomeArquivo\": \"declaracao.odt\" }")]
    public void Ler_ExigenciaComModelo_RecusaPropriedade(string propriedade)
    {
        LeituraDoDocumentoDaConfiguracao leitura = new(new EsquemaDoDocumentoDaConfiguracao());
        Result<DocumentoLido> resultado = leitura.Ler($$"""
            { "formato": "uniplus.selecao.configuracao", "versaoFormato": 1,
              "documentosExigidos": { "exigencias": [ { "chave": "declaracao", {{propriedade}} } ] } }
            """);
        resultado.IsFailure.Should().BeTrue();
    }
}
