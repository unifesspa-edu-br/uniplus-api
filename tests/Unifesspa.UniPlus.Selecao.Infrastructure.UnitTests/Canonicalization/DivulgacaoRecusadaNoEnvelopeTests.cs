namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class DivulgacaoRecusadaNoEnvelopeTests
{
    [Fact]
    public void LerDivulgacao_RegraDesconhecida_NaoRepeteValor()
    {
        const string valor = "ExemploRegraDesconhecida";
        JsonObject documento = JsonNode.Parse("""{"divulgacao":{"camposPublicos":["NOME_ABREVIADO"],"regraNomeAbreviado":"ExemploRegraDesconhecida","justificativa":null}}""")!.AsObject();
        LeitorEnvelope leitor = new();
        LeituraDaDivulgacaoETaxa.LerDivulgacao(leitor, documento);
        FieldError causa = leitor.Falha<object>().Errors.Should().ContainSingle().Subject;
        causa.Error.Code.Should().Be("EnvelopeCodec.EnvelopeMalformado");
        causa.Error.Message.Should().Be("'divulgacao.regraNomeAbreviado' deve ser uma regra conhecida.");
        causa.Error.Message.Should().NotContainEquivalentOf(valor);
        causa.Field.Should().BeNull();
    }

    [Theory(DisplayName = "A regra de abreviação do nome existe se, e somente se, o nome é publicado abreviado")]
    [InlineData("""{"divulgacao":{"camposPublicos":["NOME_ABREVIADO","NUMERO_INSCRICAO"],"regraNomeAbreviado":null,"justificativa":null}}""")]
    [InlineData("""{"divulgacao":{"camposPublicos":["NOME","NUMERO_INSCRICAO"],"regraNomeAbreviado":"iniciais_mais_ultimo_sobrenome","justificativa":"Justificativa fictícia"}}""")]
    public void LerDivulgacao_RegraSemCorresponderAosCampos_Recusa(string bloco)
    {
        LeitorEnvelope leitor = new();

        LeituraDaDivulgacaoETaxa.LerDivulgacao(leitor, JsonNode.Parse(bloco)!.AsObject());

        leitor.Falha<object>().Errors.Should().ContainSingle().Which.Error.Message.Should()
            .Be("'divulgacao.regraNomeAbreviado' tem de estar presente se, e somente se, 'camposPublicos' contém 'NOME_ABREVIADO'.");
    }
}
