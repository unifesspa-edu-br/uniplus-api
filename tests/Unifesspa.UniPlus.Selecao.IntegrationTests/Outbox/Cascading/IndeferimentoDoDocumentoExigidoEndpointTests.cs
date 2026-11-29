namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json.Nodes;

using AwesomeAssertions;

/// <summary>
/// A obrigatoriedade do documento exigido é declarada pelo pedido: a falta recusa com 422 no campo, sem gravar nada, e
/// falso declarado vale.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class IndeferimentoDoDocumentoExigidoEndpointTests(CascadingFixture ambiente)
{
    private const string Obrigatorio = "obrigatorio";

    [Fact(DisplayName = "A obrigatoriedade omitida é recusada no campo, sem gravar nada")]
    public async Task ObrigatoriedadeOmitida_Recusa422NoCampo()
    {
        CenarioDoDocumentoExigido cenario = await CenarioDoDocumentoExigido.SemearAsync(ambiente);
        JsonObject regra = cenario.Regra();
        regra["documento"]!["indeferimento"]!.AsObject().Remove(Obrigatorio).Should().BeTrue();

        await cenario.ExigirRecusaSemGravarAsync(regra, (CenarioDoDocumentoExigido.CampoDoIndeferimento(Obrigatorio), CenarioDoDocumentoExigido.Obrigatorio));
    }

    [Fact(DisplayName = "A obrigatoriedade nula é recusada como a omitida")]
    public async Task ObrigatoriedadeNula_Recusa422NoCampo()
    {
        CenarioDoDocumentoExigido cenario = await CenarioDoDocumentoExigido.SemearAsync(ambiente);
        JsonObject regra = cenario.Regra();
        regra["documento"]!["indeferimento"]![Obrigatorio] = null;

        await cenario.ExigirRecusaSemGravarAsync(regra, (CenarioDoDocumentoExigido.CampoDoIndeferimento(Obrigatorio), CenarioDoDocumentoExigido.Obrigatorio));
    }

    [Theory(DisplayName = "A obrigatoriedade declarada é aceita e lida de volta como foi declarada")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ObrigatoriedadeDeclarada_Aceita(bool obrigatorio)
    {
        CenarioDoDocumentoExigido cenario = await CenarioDoDocumentoExigido.SemearAsync(ambiente);
        JsonObject regra = cenario.Regra();
        regra["documento"]!["indeferimento"]![Obrigatorio] = obrigatorio;

        await cenario.ExigirAceiteAsync(regra);

        JsonNode lido = (await cenario.LerDocumentosExigidosAsync()).Single()!["indeferimento"]!;
        lido[Obrigatorio]!.GetValue<bool>().Should().Be(obrigatorio);
    }

    [Fact(DisplayName = "O indeferimento ausente recusa só a obrigatoriedade, no campo dela")]
    public async Task IndeferimentoAusente_RecusaAObrigatoriedade()
    {
        CenarioDoDocumentoExigido cenario = await CenarioDoDocumentoExigido.SemearAsync(ambiente);
        JsonObject regra = cenario.Regra();
        regra["documento"]!.AsObject().Remove("indeferimento").Should().BeTrue();

        await cenario.ExigirRecusaSemGravarAsync(
            regra, (CenarioDoDocumentoExigido.CampoDoIndeferimento(Obrigatorio), CenarioDoDocumentoExigido.Obrigatorio));
    }

    [Fact(DisplayName = "A regra de documento sem bloco de indeferimento de grupo é aceita")]
    public async Task RegraDeDocumentoSemBlocoDeGrupo_Aceita()
    {
        CenarioDoDocumentoExigido cenario = await CenarioDoDocumentoExigido.SemearAsync(ambiente);
        JsonObject regra = cenario.Regra();
        regra.ContainsKey("indeferimento").Should().BeFalse();

        await cenario.ExigirAceiteAsync(regra);

        (await cenario.LerDocumentosExigidosAsync()).Should().ContainSingle();
    }
}
