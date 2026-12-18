namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class RetificacaoDaHomologacaoComMotivoFavoravelEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Retificar_SemMotivoFavoravel_RecusaSemGravar()
    {
        (HttpClient cliente, Guid processo, Guid documento) = await ProcessoPublicadoSemOMotivoFavoravelDeTeste.PublicadoAntigoAsync(fixture);
        (JsonObject original, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        int linhas = await ContarMotivosAsync(processo);
        (int Versoes, int Atos, string Situacao) estado = await EstadoDaAnaliseDeTeste.LerAsync(fixture, processo);
        JsonObject enviado = original.DeepClone().AsObject();
        MudarOFimDaPrimeiraFase(enviado, 1);
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, enviado);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("cobertura_insuficiente");
        await ConferirSemGravacaoAsync(cliente, processo, original, etag, linhas, estado);
    }

    private async Task ConferirSemGravacaoAsync(HttpClient cliente, Guid processo, JsonObject original, string etag, int linhas, (int Versoes, int Atos, string Situacao) estado)
    {
        (JsonObject atual, string etagAtual) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonNode.DeepEquals(atual, original).Should().BeTrue();
        etagAtual.Should().Be(etag);
        (await ContarMotivosAsync(processo)).Should().Be(linhas);
        (await VersoesAsync(fixture, processo)).Should().Be(1);
        (await EstadoDaAnaliseDeTeste.LerAsync(fixture, processo)).Should().Be(estado);
    }

    [Fact]
    public async Task Retificar_ComMotivoFavoravelNaFasePublicada_GravaNaSegundaVersao()
    {
        (HttpClient cliente, Guid processo, Guid documento) = await ProcessoPublicadoSemOMotivoFavoravelDeTeste.PublicadoAntigoAsync(fixture);
        (JsonObject enviado, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        // A exportação omite a lista vazia: sem a condição do INEP, a versão antiga não tem nenhum motivo.
        (enviado["motivosDeDecisao"] ??= new JsonArray()).AsArray().Add(MotivoFavoravelDaInclusao());
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, enviado);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        atual["versao"]!.GetValue<int>().Should().Be(2);
        (await VersoesAsync(fixture, processo)).Should().Be(2);
        await ConferirEntradaDoFavoravelAsync(processo);
    }

    private static JsonObject MotivoFavoravelDaInclusao() => new()
    {
        ["faseChave"] = "fase_resultado_final",
        ["tipoDeDecisaoCodigo"] = "HOMOLOGACAO_DAS_INSCRICOES",
        ["codigo"] = MotivosDaHomologacaoDeTeste.CodigoFavoravel,
        ["justificativaDaInclusao"] = "Inclusão prevista na retificação.",
    };

    private async Task ConferirEntradaDoFavoravelAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        List<MotivoDeDecisaoDoProcesso> motivos = await db.MotivosDeDecisaoDoProcesso.AsNoTracking().Where(m => m.ProcessoSeletivoId == processo).ToListAsync();
        motivos.Single(m => m.Codigo.Valor == MotivosDaHomologacaoDeTeste.CodigoFavoravel).Vigencia.VersaoDoEditalDeEntrada.Should().Be(2);
    }

    private async Task<int> ContarMotivosAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().MotivosDeDecisaoDoProcesso.CountAsync(m => m.ProcessoSeletivoId == processo);
    }
}
