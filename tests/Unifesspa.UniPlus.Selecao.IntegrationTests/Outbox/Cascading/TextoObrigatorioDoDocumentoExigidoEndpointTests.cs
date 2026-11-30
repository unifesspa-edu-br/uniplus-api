namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json.Nodes;

/// <summary>
/// O <c>PUT /processos-seletivos/{id}/documentos-exigidos</c> com o dado ou o valor da condição do gatilho, ou a referência, a
/// abrangência ou a situação da base legal, omitidos, nulos ou em branco: 422 no campo, um item por campo, na mesma resposta
/// das demais recusas do pedido, e nada gravado.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class TextoObrigatorioDoDocumentoExigidoEndpointTests(CascadingFixture ambiente)
{
    private const string ReferenciaObrigatoria = "uniplus.selecao.documento_exigido_base_legal.referencia_obrigatoria";
    private const string AbrangenciaObrigatoria = "uniplus.selecao.documento_exigido_base_legal.abrangencia_obrigatoria";
    private const string SituacaoObrigatoria = "uniplus.selecao.documento_exigido_base_legal.situacao_obrigatoria";

    [Theory(DisplayName = "O dado ou o valor da condição, omitido, nulo ou em branco, é recusado no campo, sem gravar nada")]
    [InlineData("dado", "omitido")]
    [InlineData("dado", "nulo")]
    [InlineData("dado", "em branco")]
    [InlineData("valor", "omitido")]
    [InlineData("valor", "nulo")]
    [InlineData("valor", "em branco")]
    public async Task Condicao_SemDadoOuValor_RecusaOCampo(string campo, string situacao)
    {
        CenarioDoDocumentoExigido cenario = await CenarioDoDocumentoExigido.SemearAsync(ambiente);
        JsonObject regra = cenario.Regra();
        Declarar(Condicao(regra), campo, situacao);

        await cenario.ExigirRecusaSemGravarAsync(regra, (CenarioDoDocumentoExigido.CampoDaCondicao(campo), CenarioDoDocumentoExigido.Obrigatorio));
    }

    [Fact(DisplayName = "O dado e o valor da condição omitidos são recusados na mesma resposta, um item por campo")]
    public async Task Condicao_SemDadoNemValor_RecusaOsDoisCampos()
    {
        CenarioDoDocumentoExigido cenario = await CenarioDoDocumentoExigido.SemearAsync(ambiente);
        JsonObject regra = cenario.Regra();
        Condicao(regra).Remove("dado");
        Condicao(regra).Remove("valor");

        await cenario.ExigirRecusaSemGravarAsync(
            regra,
            (CenarioDoDocumentoExigido.CampoDaCondicao("dado"), CenarioDoDocumentoExigido.Obrigatorio),
            (CenarioDoDocumentoExigido.CampoDaCondicao("valor"), CenarioDoDocumentoExigido.Obrigatorio));
    }

    [Theory(DisplayName = "A referência da base legal, omitida, nula ou em branco, é recusada no campo, sem gravar nada")]
    [InlineData("omitido")]
    [InlineData("nulo")]
    [InlineData("em branco")]
    public async Task BaseLegal_SemReferencia_RecusaOCampo(string situacao)
    {
        CenarioDoDocumentoExigido cenario = await CenarioDoDocumentoExigido.SemearAsync(ambiente);
        JsonObject regra = cenario.Regra();
        JsonObject baseLegal = BaseLegalValida();
        Declarar(baseLegal, "referencia", situacao);
        Indeferimento(regra)["basesLegais"] = new JsonArray(baseLegal);

        await cenario.ExigirRecusaSemGravarAsync(regra, (CampoDaBaseLegal("referencia"), ReferenciaObrigatoria));
    }

    [Fact(DisplayName = "A abrangência e a situação da base legal omitidas são recusadas na mesma resposta, junto da referência da outra base")]
    public async Task BaseLegal_SemAbrangenciaNemSituacao_AcumulaComAsDemais()
    {
        CenarioDoDocumentoExigido cenario = await CenarioDoDocumentoExigido.SemearAsync(ambiente);
        JsonObject regra = cenario.Regra();
        JsonObject semAbrangenciaNemSituacao = BaseLegalValida();
        semAbrangenciaNemSituacao.Remove("abrangencia");
        semAbrangenciaNemSituacao.Remove("situacao");
        JsonObject semReferencia = BaseLegalValida();
        semReferencia.Remove("referencia");
        Indeferimento(regra)["basesLegais"] = new JsonArray(semAbrangenciaNemSituacao, semReferencia);

        await cenario.ExigirRecusaSemGravarAsync(
            regra,
            (CampoDaBaseLegal("abrangencia"), AbrangenciaObrigatoria),
            (CampoDaBaseLegal("situacao"), SituacaoObrigatoria),
            (CampoDaBaseLegal("referencia", posicao: 1), ReferenciaObrigatoria));
    }

    private static string CampoDaBaseLegal(string campo, int posicao = 0) =>
        CenarioDoDocumentoExigido.CampoDoIndeferimento($"basesLegais[{posicao}].{campo}");

    private static JsonObject BaseLegalValida() => new()
    {
        ["referencia"] = "Lei Federal X",
        ["abrangencia"] = "FEDERAL",
        ["situacao"] = "RESOLVIDO",
    };

    private static JsonObject Condicao(JsonObject regra) =>
        CenarioDoDocumentoExigido.DocumentoDe(regra)["aplicabilidade"]!["condicoes"]![0]!.AsObject();

    private static JsonObject Indeferimento(JsonObject regra) =>
        CenarioDoDocumentoExigido.DocumentoDe(regra)["indeferimento"]!.AsObject();

    private static void Declarar(JsonObject objeto, string campo, string situacao)
    {
        switch (situacao)
        {
            case "omitido":
                objeto.Remove(campo);
                break;
            case "nulo":
                objeto[campo] = null;
                break;
            default:
                objeto[campo] = "   ";
                break;
        }
    }
}
