namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class DadosDerivadosRecusadosNoEnvelopeTests
{
    [Fact]
    public void LerDadosDerivados_CodigoRepetido_NaoRepeteValor()
    {
        const string valor = "EXEMPLO_DADO_REPETIDO";
        JsonObject dado = JsonNode.Parse("""{"codigo":"EXEMPLO_DADO_REPETIDO","nome":"Dado de exemplo","descricao":"Descrição de exemplo","componenteExibicao":null,"tipo":"NUMERICO","quantidadeDeValores":"VALOR_UNICO","classificacaoProtecao":"PESSOAL","hipoteseLegal":"CUMPRIMENTO_OBRIGACAO_LEGAL","finalidadeTratamento":"Finalidade de exemplo"}""")!.AsObject();
        JsonObject documento = new() { ["dadosCalculados"] = new JsonArray(dado, dado.DeepClone()) };
        LeitorEnvelope leitor = new();
        LeituraDosDadosDerivados.LerDadosDerivados(leitor, documento);
        FieldError causa = leitor.Falha<object>().Errors.Should().ContainSingle().Subject;
        causa.Error.Code.Should().Be("EnvelopeCodec.EnvelopeMalformado");
        causa.Error.Message.Should().Be("Envelope malformado em 'dadosCalculados': um dado aparece mais de uma vez.");
        causa.Error.Message.Should().NotContainEquivalentOf(valor);
        causa.Field.Should().BeNull();
    }
}
