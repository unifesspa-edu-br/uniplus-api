namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.Logging;

using NSubstitute;
using NSubstitute.Core;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class RecusaDaProjecaoDaVersaoPublicadaTests
{
    private const string Valor = "VALOR_INVALIDO";

    [Theory]
    [InlineData("oferta", "ofertas.ofertaCursoOrigemId", """{"distribuicao":[{"ofertaCursoOrigemId":"VALOR_INVALIDO"}],"ofertas":[]}""")]
    [InlineData("código da oferta", "ofertas.ofertaCursoCodigo", """{"distribuicao":[{"ofertaCursoOrigemId":"VALOR_INVALIDO"}],"ofertas":[{"ofertaCursoOrigemId":"VALOR_INVALIDO"}]}""")]
    [InlineData("fase", "cronogramaFases.fases.id", """{"formularios":[{"faseId":"VALOR_INVALIDO"}]}""")]
    [InlineData("fase", "cronogramaFases.fases.codigo", """{"etapas":[{"faseCodigo":"VALOR_INVALIDO"}]}""")]
    [InlineData("fase", "cronogramaFases.fases.tipoFaseOrigemId", """{"motivosDeDecisao":[{"lugar":{"tipo":"FASE","id":"VALOR_INVALIDO"}}]}""")]
    [InlineData("fase", "cronogramaFases.fases.tipoFaseOrigemId", """{"cronogramaFases":{"fases":[{"tipoFaseOrigemId":"VALOR_INVALIDO","chave":"a"},{"tipoFaseOrigemId":"VALOR_INVALIDO","chave":"b"}]},"motivosDeDecisao":[{"lugar":{"tipo":"FASE","id":"VALOR_INVALIDO"}}]}""")]
    [InlineData("etapa", "etapas.id", """{"documentosExigidos":{"exigencias":[{"exigidoNaEtapaId":"VALOR_INVALIDO"}]}}""")]
    [InlineData("etapa", "etapas.id", """{"motivosDeDecisao":[{"lugar":{"tipo":"ETAPA","id":"VALOR_INVALIDO"}}]}""")]
    [InlineData("etapa", "etapas.id", """{"classificacao":{"regrasEliminacao":[{"parametros":{"etapaId":"VALOR_INVALIDO"}}]}}""")]
    [InlineData("etapa", "etapas.id", """{"classificacao":{},"criteriosDesempate":[{"parametros":{"etapaId":"VALOR_INVALIDO"}}]}""")]
    [InlineData("item de avaliação", "etapas.itensDeAvaliacao.id", """{"etapas":[{"recursos":[{"procedimentos":[{"alvo":{"tipo":"ITEM_AVALIACAO","valor":"VALOR_INVALIDO"}}]}]}]}""")]
    [InlineData("exigência", "documentosExigidos.exigencias.exigenciaId", """{"documentosExigidos":{},"regrasDeComprovacao":[{"exigenciaId":"VALOR_INVALIDO"}]}""")]
    [InlineData("publicação", "publicacaoDeReferenciaId", """{"etapas":[{"recursos":[{"publicacaoDeReferenciaId":"VALOR_INVALIDO"}]}]}""")]
    [InlineData("tipo de alvo", "procedimentos.alvo.tipo", """{"etapas":[{"recursos":[{"procedimentos":[{"alvo":{"tipo":"VALOR_INVALIDO","valor":"x"}}]}]}]}""")]
    [InlineData("tipo de ato", "publicacoesPrevistas.atoCodigo", """{"etapas":[{"publicacoesPrevistas":[{"atoCodigo":"VALOR_INVALIDO"}]}]}""")]
    [InlineData("lugar de decisão", "motivosDeDecisao.lugar.tipo", """{"motivosDeDecisao":[{"lugar":{"tipo":"VALOR_INVALIDO"}}]}""")]
    [InlineData("documento", "$", """["VALOR_INVALIDO"]""")]
    [InlineData("fase", "cronogramaFases.fases.id", """{"documentosExigidos":{"referenciaTemporalDosDados":{"tipo":"INICIO_FASE","faseId":"VALOR_INVALIDO"}}}""")]
    public void Projetar_ReferenciaInvalida_RecusaSemRevelarValor(string referencia, string caminho, string congelado)
    {
        ILogger<ProjecaoDaVersaoPublicada> registro = Substitute.For<ILogger<ProjecaoDaVersaoPublicada>>();
        registro.IsEnabled(LogLevel.Warning).Returns(true);
        Result<JsonObject> resultado = CriarProjecao(registro).Projetar(new(Guid.Empty, 1, DateTimeOffset.UnixEpoch, congelado));
        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(ErrosCodecEnvelope.EnvelopeMalformado);
        resultado.Error.Message.Should().Be(ApoioDaProjecaoDaVersaoPublicada.MensagemDaRecusa).And.NotContain(Valor);
        resultado.Errors.Should().ContainSingle().Which.Field.Should().BeNull();
        ConferirPontoDaRecusa(registro, referencia, caminho);
    }

    [Fact]
    public void Projetar_JsonInvalido_PropagaOutraExcecao()
    {
        Action projetar = () => ApoioDaProjecaoDaVersaoPublicada.CriarProjecao().Projetar(new(Guid.Empty, 1, DateTimeOffset.UnixEpoch, "{"));
        projetar.Should().Throw<JsonException>();
    }

    private static void ConferirPontoDaRecusa(ILogger<ProjecaoDaVersaoPublicada> registro, string referencia, string caminho)
    {
        ICall chamada = registro.ReceivedCalls().Single(item => item.GetMethodInfo().Name == nameof(ILogger.Log));
        chamada.GetArguments()[0].Should().Be(LogLevel.Warning);
        IReadOnlyList<KeyValuePair<string, object?>> dados = (IReadOnlyList<KeyValuePair<string, object?>>)chamada.GetArguments()[2]!;
        dados.Should().Contain(item => item.Key == "Referencia" && Equals(item.Value, referencia));
        dados.Should().Contain(item => item.Key == "Caminho" && Equals(item.Value, caminho));
        dados.Should().NotContain(item => item.Value != null && item.Value.ToString()!.Contains(Valor, StringComparison.Ordinal));
        chamada.GetArguments()[2]!.ToString().Should().NotContain(Valor);
    }

    private static ProjecaoDaVersaoPublicada CriarProjecao(ILogger<ProjecaoDaVersaoPublicada> registro) =>
        new(new EsquemaDoDocumentoDaConfiguracao(), registro);
}
