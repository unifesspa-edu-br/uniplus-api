namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class OpcoesDosDadosNoDocumentoTests
{
    private static readonly EsquemaDoDocumentoDaConfiguracao Esquema = new();

    [Fact]
    public void Exportar_EnemComLimites_DeclaraSomenteMaxima()
    {
        const string congelado = """{ "opcoesDosDados": [{ "dadoCodigo": "EDICOES_DO_ENEM", "opcoes": [{ "codigo": "2024", "rotulo": "2024" }], "quantidadeMinimaDeEscolhas": 1, "quantidadeMaximaDeEscolhas": 1 }] }""";
        JsonObject documento = ApoioDaProjecaoDaVersaoPublicada.CriarProjecao(Esquema).Projetar(new(Guid.Empty, 1, DateTimeOffset.UnixEpoch, congelado)).Value!;
        JsonObject dado = documento["coleta"]!["opcoesDosDados"]![0]!.AsObject();
        dado.ContainsKey("quantidadeMinimaDeEscolhas").Should().BeFalse();
        dado["quantidadeMaximaDeEscolhas"]!.GetValue<int>().Should().Be(1);
        Esquema.Avaliar(documento).Should().BeEmpty();
    }

    [Fact]
    public void Avaliar_OpcoesNoItem_RecusaNoPonteiro()
    {
        JsonObject documento = JsonNode.Parse("""{ "formato":"uniplus.selecao.configuracao", "versaoFormato":1, "formularios":[{"codigo":"INSCRICAO", "itens":[{"codigoDoDado":"DADO", "opcoes":[]}]}] }""")!.AsObject();
        Esquema.Avaliar(documento).Should().Contain(erro => erro.Field == "/formularios/0/itens/0/opcoes" && erro.Error.Code == DocumentoDaConfiguracaoErrorCodes.CampoDesconhecido);
    }
}
