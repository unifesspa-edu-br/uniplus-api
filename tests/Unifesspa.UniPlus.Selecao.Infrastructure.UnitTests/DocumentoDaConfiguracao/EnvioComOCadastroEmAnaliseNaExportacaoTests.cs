namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Kernel.Results;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class EnvioComOCadastroEmAnaliseNaExportacaoTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Projetar_EnvioDeclarado_PreservaOValor(bool valor)
    {
        JsonObject formulario = Projetar($$"""{"formularios":[{"codigo":"INSCRICAO","permiteEnviarComOCadastroEmAnalise":{{valor.ToString().ToLowerInvariant()}}}]}""");

        formulario["permiteEnviarComOCadastroEmAnalise"]!.GetValue<bool>().Should().Be(valor);
    }

    [Theory]
    [InlineData("")]
    [InlineData(",\"permiteEnviarComOCadastroEmAnalise\":null")]
    public void Projetar_EnvioAusenteOuNulo_OmiteAChave(string declaracao)
    {
        JsonObject formulario = Projetar($"{{\"formularios\":[{{\"codigo\":\"INSCRICAO\"{declaracao}}}]}}");

        formulario.ContainsKey("permiteEnviarComOCadastroEmAnalise").Should().BeFalse();
    }

    [Fact]
    public void Projetar_DocumentoLidoComFalse_PreservaFalse()
    {
        const string documento = """{"formato":"uniplus.selecao.configuracao","versaoFormato":1,"formularios":[{"codigo":"INSCRICAO","permiteEnviarComOCadastroEmAnalise":false}]}""";
        Result<DocumentoLido> leitura = new LeituraDoDocumentoDaConfiguracao(new EsquemaDoDocumentoDaConfiguracao()).Ler(documento);

        leitura.IsSuccess.Should().BeTrue();
        JsonObject formulario = Projetar(leitura.Value!.Documento.ToJsonString());
        formulario["permiteEnviarComOCadastroEmAnalise"]!.GetValue<bool>().Should().BeFalse();
    }

    private static JsonObject Projetar(string congelado) => ApoioDaProjecaoDaVersaoPublicada.CriarProjecao()
        .Projetar(new(Guid.Empty, 1, DateTimeOffset.UnixEpoch, congelado)).Value!["formularios"]![0]!.AsObject();
}
