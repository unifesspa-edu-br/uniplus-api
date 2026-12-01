namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class LeituraDosDonosDosDadosCalculadosTests
{
    [Fact(DisplayName = "O dono de cada dado calculado volta do envelope como foi escrito")]
    public void Ler_DonosEscritos_VoltamIguais()
    {
        JsonObject payload = JsonNode.Parse("""{"documentosExigidos":{"donosDosDadosCalculados":[{"dado":"MODALIDADE","formulario":"INSCRICAO"},{"dado":"FAIXA_ETARIA","formulario":"ISENCAO_TAXA"}]}}""")!.AsObject();
        LeitorEnvelope leitor = new();

        IReadOnlyList<FormulariosDonosDosDadosCalculados.DonoDoDado> donos = LeituraDosDonosDosDadosCalculados.Ler(leitor, payload);

        leitor.Falhou.Should().BeFalse();
        donos.Select(static d => (d.Dado, d.FormularioCodigo)).Should().Equal(("MODALIDADE", "INSCRICAO"), ("FAIXA_ETARIA", "ISENCAO_TAXA"));
    }

    [Fact(DisplayName = "O envelope sem o bloco dos donos dos dados calculados é recusado")]
    public void Ler_SemOBloco_RecusaEnvelope()
    {
        JsonObject payload = JsonNode.Parse("""{"documentosExigidos":{}}""")!.AsObject();
        LeitorEnvelope leitor = new();

        LeituraDosDonosDosDadosCalculados.Ler(leitor, payload);

        leitor.Falhou.Should().BeTrue();
    }
}
