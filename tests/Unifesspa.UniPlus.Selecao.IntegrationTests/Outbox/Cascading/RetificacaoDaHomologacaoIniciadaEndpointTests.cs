namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class RetificacaoDaHomologacaoIniciadaEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A homologação com avaliação iniciada dispensa o motivo favorável na retificação")]
    public async Task Retificar_HomologacaoComAvaliacaoIniciadaSemMotivoFavoravel_AceitaEGravaVersao2() =>
        await ConferirAceitacaoAsync(semTipoDeDecisao: false);

    [Fact(DisplayName = "A homologação com avaliação iniciada dispensa a declaração do tipo de decisão")]
    public async Task Retificar_HomologacaoComAvaliacaoIniciadaSemTipoDeDecisao_AceitaEGravaVersao2() =>
        await ConferirAceitacaoAsync(semTipoDeDecisao: true);

    [Fact(DisplayName = "Sem avaliação iniciada o reenvio sem motivo favorável é recusado")]
    public async Task Retificar_HomologacaoSemAvaliacaoIniciadaSemMotivoFavoravel_RecusaSemGravar()
    {
        (HttpClient cliente, Guid processo, Guid documento) = await ProcessoPublicadoSemOMotivoFavoravelDeTeste.PublicadoAntigoAsync(fixture);
        (JsonObject enviado, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        int motivos = await ContarMotivosAsync(processo);
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, enviado.DeepClone().AsObject());
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("cobertura_insuficiente");
        (JsonObject atual, string etagAtual) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonNode.DeepEquals(atual, enviado).Should().BeTrue();
        etagAtual.Should().Be(etag);
        (await VersoesAsync(fixture, processo)).Should().Be(1);
        (await ContarMotivosAsync(processo)).Should().Be(motivos);
    }

    private async Task ConferirAceitacaoAsync(bool semTipoDeDecisao)
    {
        (HttpClient cliente, Guid processo, Guid documento) = await ProcessoPublicadoSemOMotivoFavoravelDeTeste.PublicadoAntigoAsync(fixture, semTipoDeDecisao);
        await AvaliacaoDaHomologacaoIniciadaDeTeste.SemearAsync(fixture, processo);
        (JsonObject enviado, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        ConferirDeclaracoes(enviado, semTipoDeDecisao);
        int motivos = await ContarMotivosAsync(processo);
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, enviado);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        atual["versao"]!.GetValue<int>().Should().Be(2);
        (await VersoesAsync(fixture, processo)).Should().Be(2);
        (await ContarMotivosAsync(processo)).Should().Be(motivos);
    }

    private static void ConferirDeclaracoes(JsonObject configuracao, bool semTipoDeDecisao)
    {
        (configuracao["motivosDeDecisao"] as JsonArray ?? []).Should().BeEmpty();
        if (semTipoDeDecisao)
        {
            JsonNode fase = configuracao["cronograma"]!["fases"]!.AsArray().Single(f => f!["chave"]!.GetValue<string>() == "fase_resultado_final")!;
            (fase["tiposDeDecisao"] as JsonArray ?? []).Should().BeEmpty();
        }
    }

    private async Task<int> ContarMotivosAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().MotivosDeDecisaoDoProcesso.CountAsync(m => m.ProcessoSeletivoId == processo);
    }
}
