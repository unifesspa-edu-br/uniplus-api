namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
public sealed class RecusasDosPareceresEndpointTests(CascadingFixture fixture)
{
    private const string Texto = "Fundamentação fictícia reservada da banca";

    [Fact(DisplayName = "O pedido com vários erros recebe todos na mesma resposta, sem dado de pessoa, e nada é gravado")]
    public async Task Emitir_VariosErros_DevolveTodos()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(8);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas, soPelaRedacao: 1);
        Guid desconhecida = Guid.NewGuid();

        using HttpResponseMessage resposta = await banca.PostarAsync(
            await banca.IntegranteAsync(), FavoravelComItensETexto(banca.Cenario, calculo, [pessoas[5], pessoas[7], desconhecida]));

        await ExigirRecusasAsync(resposta, HttpStatusCode.UnprocessableEntity,
            ("itensDescumpridos", "itens_descumpridos_nao_admitidos"), ("textoComplementar", "texto_nao_admitido_no_deferimento"),
            ("inscricaoIds[2]", "inscricao_nao_disponivel"), ("inscricaoIds[0]", "motivo_com_sentido_incompativel"),
            ("inscricaoIds[1]", "motivo_com_sentido_incompativel"), ("inscricaoIds", "causas_diferentes"));
        (await resposta.Content.ReadAsStringAsync()).Should().NotContain(Texto).And.NotContain(desconhecida.ToString()).And.NotContain(pessoas[5].ToString());
        (await banca.Cenario.LerPareceresAsync()).Should().BeEmpty();
    }

    private static object FavoravelComItensETexto(CenarioDoParecerSobreOCalculo cenario, CalculoDaClassificacao calculo, Guid[] inscricoes) => new
    {
        calculoId = calculo.Id,
        motivoId = cenario.MotivoFavoravel,
        inscricaoIds = inscricoes,
        itensDescumpridos = new[] { "3.8" },
        textoComplementar = Texto,
    };

    [Fact(DisplayName = "O cálculo substituído é recusado com conflito, e o inexistente como dado inválido")]
    public async Task Emitir_CalculoQueNaoServe_Recusa()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        CalculoDaClassificacao antigo = await banca.Cenario.CalcularAsync(pessoas);
        await banca.Cenario.CalcularAsync(pessoas);
        string conta = await banca.IntegranteAsync();

        using HttpResponseMessage substituido = await banca.FavoravelAsync(conta, antigo, pessoas[0]);
        using HttpResponseMessage inexistente = await banca.PostarAsync(conta,
            new { calculoId = Guid.NewGuid(), motivoId = banca.Cenario.MotivoFavoravel, inscricaoIds = new[] { pessoas[0] } });

        await ExigirRecusasAsync(substituido, HttpStatusCode.Conflict, ("calculoId", "calculo_substituido"));
        await ExigirRecusasAsync(inexistente, HttpStatusCode.UnprocessableEntity, ("calculoId", "calculo_informado_invalido"));
        (await banca.Cenario.LerPareceresAsync()).Should().BeEmpty();
    }

    [Fact(DisplayName = "Publicado o resultado do item, o parecer é recusado com 409, nada é gravado e a consulta diz que não aceita parecer")]
    public async Task Emitir_ResultadoPublicado_Recusa()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas);
        string conta = await banca.IntegranteAsync();
        await banca.Cenario.PublicarAsync(calculo);

        using HttpResponseMessage resposta = await banca.FavoravelAsync(conta, calculo, pessoas[0]);
        using HttpResponseMessage situacao = await banca.ConsultarAsync(conta, "/situacao");

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain(ParecerDaInscricaoErrorCodes.ResultadoJaPublicado);
        (await banca.Cenario.LerPareceresAsync()).Should().BeEmpty();
        (await situacao.Content.ReadAsStringAsync()).Should().Contain(ParecerDaInscricaoErrorCodes.ResultadoJaPublicado);
    }

    [Fact(DisplayName = "Acima de mil inscrições o pedido é recusado")]
    public async Task Emitir_AcimaDoLimite_Recusa()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        Guid[] pessoas = [.. Enumerable.Range(0, InscricoesDoPedidoDeParecer.Limite + 1).Select(static _ => Guid.NewGuid())];

        using HttpResponseMessage resposta = await banca.PostarAsync(await banca.IntegranteAsync(),
            new { calculoId = Guid.NewGuid(), motivoId = banca.Cenario.MotivoFavoravel, inscricaoIds = pessoas });

        await ExigirRecusasAsync(resposta, HttpStatusCode.UnprocessableEntity, ("inscricaoIds", "lote_acima_do_limite"));
    }

    [Fact(DisplayName = "Sem a chave de idempotência, o pedido é recusado e nada é gravado")]
    public async Task Emitir_SemChave_Recusa()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas);
        string pedido = JsonSerializer.Serialize(new { calculoId = calculo.Id, motivoId = banca.Cenario.MotivoFavoravel, inscricaoIds = new[] { pessoas[0] } });

        using HttpResponseMessage resposta = await banca.EnviarAsync(await banca.IntegranteAsync(), pedido, chave: null);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await banca.Cenario.LerPareceresAsync()).Should().BeEmpty();
    }

    internal static async Task ExigirRecusasAsync(HttpResponseMessage resposta, HttpStatusCode status, params (string? Campo, string Codigo)[] esperadas)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(status, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        problema.RootElement.GetProperty("errors").EnumerateArray()
            .Select(static erro => (Campo: erro.TryGetProperty("field", out JsonElement campo) ? campo.GetString() : null,
                Codigo: erro.GetProperty("code").GetString()!.Split('.')[^1]))
            .Should().Equal(esperadas);
    }
}
