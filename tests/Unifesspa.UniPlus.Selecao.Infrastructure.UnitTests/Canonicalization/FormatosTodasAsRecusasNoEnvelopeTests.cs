namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class FormatosTodasAsRecusasNoEnvelopeTests
{
    [Fact]
    public void LerFormatosPermitidos_FormatoCongeladoCom25Megabytes_PreservaTamanho()
    {
        JsonObject item = JsonNode.Parse("""{"formatosPermitidos":{"qualquer":false,"lista":[{"formato":"PDF","tamanhoMaximoBytesMax":26214400}]}}""")!.AsObject();
        LeitorEnvelope leitor = new();

        FormatosPermitidos? formatos = LeituraDosFormatosEBasesLegais.LerFormatosPermitidos(leitor, item, "exigencia");

        leitor.Falhou.Should().BeFalse();
        formatos!.Lista.Should().ContainSingle().Which.TamanhoMaximoBytesMax.Should().Be(25 * 1024 * 1024);
    }

    [Fact]
    public void LerFormatos_ItensInvalidos_ApontaCadaPosicao()
    {
        JsonObject documento = JsonNode.Parse("""{"exigencia":{"formatosPermitidos":{"qualquer":false,"lista":[{"formato":"DOCX","tamanhoMaximoBytesMax":null},{"formato":"PDF","tamanhoMaximoBytesMax":null},{"formato":"PDF","tamanhoMaximoBytesMax":null}]}}}""")!.AsObject();
        LeitorEnvelope leitor = new();
        LeituraDosFormatosEBasesLegais.LerFormatosPermitidos(leitor, documento["exigencia"]!.AsObject(), "exigencia");

        leitor.Falha<object>().Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("exigencia.formatosPermitidos.lista[0]", "FormatosPermitidos.FormatoInvalido"),
            ("exigencia.formatosPermitidos.lista[2]", "FormatosPermitidos.FormatoDuplicado"));
    }
}
