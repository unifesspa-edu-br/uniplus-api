namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PublicacaoPeloEndpointDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class RetificacaoComMotivoNaFasePublicadaTests(CascadingFixture fixture)
{
    private const string Codigo = "RESULTADO_CONFIRMADO";
    private const string Justificativa = "Inclusão prevista na retificação.";

    [Fact]
    public async Task Retificar_SomenteMotivoEmFaseFutura_GravaNovaVersaoEPreservaAnterior()
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PublicarAsync(false);
        (JsonObject original, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonObject enviado = ComMotivo(original, Justificativa);
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, enviado);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        (JsonObject atual, string etagAtual) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        atual["versao"]!.GetValue<int>().Should().Be(2);
        atual["motivosDeDecisao"]!.AsArray().Should().Contain(m => m!["codigo"]!.GetValue<string>() == Codigo);
        etagAtual.Should().NotBe(etag);
        (JsonObject anterior, string etagAnterior) = await PrimeiraVersaoAsync(cliente, processo);
        JsonNode.DeepEquals(original, anterior).Should().BeTrue();
        etagAnterior.Should().Be(etag);
        await ConferirMotivosGravadosAsync(processo);
    }

    [Fact]
    public async Task Retificar_RetiradaDeMotivoPublicado_PreservaHistorico()
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PublicarAsync(false, true);
        (JsonObject original, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        int antes = await ContarMotivosAsync(processo);
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, SemMotivo(original));
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        (await ContarMotivosAsync(processo)).Should().Be(antes);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        MotivoDeDecisaoDoProcesso motivo = (await db.MotivosDeDecisaoDoProcesso.AsNoTracking().Where(m => m.ProcessoSeletivoId == processo).ToListAsync()).Single(m => m.Codigo.Valor == Codigo);
        motivo.Vigencia.VersaoDoEditalDeSaida.Should().Be(2);
        (JsonObject anterior, _) = await PrimeiraVersaoAsync(cliente, processo);
        (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        anterior["motivosDeDecisao"]!.AsArray().Should().Contain(m => m!["codigo"]!.GetValue<string>() == Codigo);
        atual["motivosDeDecisao"]!.AsArray().Should().NotContain(m => m!["codigo"]!.GetValue<string>() == Codigo);
    }

    [Fact]
    public async Task Retificar_RetiradaEReinclusao_GravaOutraLinha()
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PublicarAsync(false, true);
        (JsonObject original, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        int antes = await ContarMotivosAsync(processo);
        using HttpResponseMessage retirada = await EnviarComAConfiguracaoAsync(cliente, processo, documento, SemMotivo(original));
        retirada.StatusCode.Should().Be(HttpStatusCode.NoContent, await retirada.Content.ReadAsStringAsync());
        await ReincluirMotivoAsync(cliente, processo);
        (await ContarMotivosAsync(processo)).Should().Be(antes + 1);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        List<MotivoDeDecisaoDoProcesso> linhas = (await db.MotivosDeDecisaoDoProcesso.AsNoTracking().Where(m => m.ProcessoSeletivoId == processo).ToListAsync()).Where(m => m.Codigo.Valor == Codigo).ToList();
        linhas.Should().HaveCount(2);
        linhas.Should().Contain(m => m.Vigencia.VersaoDoEditalDeSaida == 2);
        linhas.Should().Contain(m => m.Vigencia.VersaoDoEditalDeEntrada == 3 && m.Vigencia.VersaoDoEditalDeSaida == null);
    }

    private async Task ReincluirMotivoAsync(HttpClient cliente, Guid processo)
    {
        (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        Guid novoDocumento = await SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
        using HttpResponseMessage reinclusao = await EnviarComAConfiguracaoAsync(cliente, processo, novoDocumento, ComMotivo(atual, Justificativa));
        reinclusao.StatusCode.Should().Be(HttpStatusCode.NoContent, await reinclusao.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Retificar_RetiradaComAvaliacaoIniciada_RecusaSemGravar()
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PublicarAsync(true, true);
        (JsonObject original, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        int antes = await ContarMotivosAsync(processo);
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, SemMotivo(original));
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("avaliacao_iniciada");
        (JsonObject atual, string etagAtual) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        etagAtual.Should().Be(etag);
        JsonNode.DeepEquals(original, atual).Should().BeTrue();
        (await ContarMotivosAsync(processo)).Should().Be(antes);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ((await db.MotivosDeDecisaoDoProcesso.AsNoTracking().Where(m => m.ProcessoSeletivoId == processo).ToListAsync()).Single(m => m.Codigo.Valor == Codigo)).Vigencia.VersaoDoEditalDeSaida.Should().BeNull();
        (await VersoesAsync(fixture, processo)).Should().Be(1);
    }

    private static JsonObject SemMotivo(JsonObject original)
    {
        JsonObject enviado = original.DeepClone().AsObject();
        JsonArray motivos = enviado["motivosDeDecisao"]!.AsArray();
        motivos.Remove(motivos.Single(m => m!["codigo"]!.GetValue<string>() == Codigo));
        return enviado;
    }

    private async Task ConferirMotivosGravadosAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        List<MotivoDeDecisaoDoProcesso> motivos = await db.MotivosDeDecisaoDoProcesso.AsNoTracking().Where(m => m.ProcessoSeletivoId == processo).ToListAsync();
        motivos.Where(m => m.Vigencia.VersaoDoEditalDeEntrada == 2).Should().ContainSingle();
        MotivoDeDecisaoDoProcesso novo = motivos.Single(m => m.Codigo.Valor == Codigo);
        novo.Vigencia.VersaoDoEditalDeEntrada.Should().Be(2);
        novo.Descricao.Should().Be("Resultado confirmado");
        novo.JustificativaDaInclusao.Should().Be(Justificativa);
        motivos.Single(m => m.Codigo.Valor == MotivosDaHomologacaoDeTeste.CodigoFavoravel).Vigencia.VersaoDoEditalDeEntrada.Should().Be(1);
        (await VersoesAsync(fixture, processo)).Should().Be(2);
    }

    [Theory]
    [InlineData(true, Justificativa, "avaliacao_iniciada")]
    [InlineData(false, null, "justificativa_obrigatoria")]
    public async Task Retificar_MotivoNaoPermitido_RecusaSemAlterarProcesso(bool iniciada, string? justificativa, string codigo)
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PublicarAsync(iniciada);
        (JsonObject original, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        int motivosAntes = await ContarMotivosAsync(processo);
        int versoesAntes = await VersoesAsync(fixture, processo);
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, ComMotivo(original, justificativa));
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain(codigo);
        (JsonObject atual, string etagAtual) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        etagAtual.Should().Be(etag);
        JsonNode.DeepEquals(original, atual).Should().BeTrue();
        (await ContarMotivosAsync(processo)).Should().Be(motivosAntes);
        (await VersoesAsync(fixture, processo)).Should().Be(versoesAntes);
    }

    private async Task<(HttpClient, Guid, Guid)> PublicarAsync(bool iniciada, bool comMotivo = false)
    {
        CascadingApiFactory api = fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        await GarantirMotivoAtivoAsync(api);
        DateTimeOffset inicio = DateTimeOffset.UtcNow.AddDays(iniciada ? -30 : 30);
        await using AsyncServiceScope escopo = api.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar abertura) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db,
            new OpcoesDoProcessoSeletivoPublicavel { Nome = $"Processo {Guid.CreateVersion7()}", InicioDaFaseDeResultado = inicio, FimDasInscricoes = inicio.AddDays(5) });
        if (comMotivo) await IncluirMotivoPublicadoAsync(db, processo);
        HttpClient cliente = api.CreateClient();
        using HttpResponseMessage resposta = await PublicacaoPeloEndpointDeTeste.PublicarAsync(cliente, processo.Id, abertura.Id);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        return (cliente, processo.Id, await SemearDocumentoConfirmadoAsync(api, processo.Id));
    }

    private static async Task IncluirMotivoPublicadoAsync(UniPlusDbContext db, ProcessoSeletivo processo)
    {
        MotivoDeDecisao origem = (await db.MotivosDeDecisao.ToListAsync()).Single(m => m.Codigo.Valor == Codigo);
        LugarDaDecisao lugar = LugarDaDecisao.DaFase(processo.CronogramaFases.Single(f => f.Chave.Valor == "fase_resultado_final").TipoFaseOrigemId);
        MotivoDeDecisaoDoProcesso escolha = EscolhaDosMotivos.Incluir(new(processo, lugar, [], origem)).Value!;
        db.MotivosDeDecisaoDoProcesso.Add(escolha);
        await db.SaveChangesAsync();
    }

    private static async Task GarantirMotivoAtivoAsync(CascadingApiFactory api)
    {
        await using AsyncServiceScope escopo = api.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo("HOMOLOGACAO_DAS_INSCRICOES", Codigo, "Resultado confirmado", null, SentidoDoMotivo.Favoravel)).Value!;
        if (!await db.MotivosDeDecisao.AnyAsync(m => m.Tipo == motivo.Tipo && m.Codigo == motivo.Codigo))
        {
            db.MotivosDeDecisao.Add(motivo);
            await db.SaveChangesAsync();
        }
    }

    private static JsonObject ComMotivo(JsonObject original, string? justificativa)
    {
        JsonObject enviado = original.DeepClone().AsObject();
        JsonObject motivo = new()
        {
            ["faseChave"] = "fase_resultado_final",
            ["tipoDeDecisaoCodigo"] = "HOMOLOGACAO_DAS_INSCRICOES",
            ["codigo"] = Codigo,
        };
        if (justificativa is not null) motivo["justificativaDaInclusao"] = justificativa;
        enviado["motivosDeDecisao"]!.AsArray().Add(motivo);
        return enviado;
    }

    private async Task<int> ContarMotivosAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await db.MotivosDeDecisaoDoProcesso.CountAsync(m => m.ProcessoSeletivoId == processo);
    }

    private static async Task<(JsonObject, string)> PrimeiraVersaoAsync(HttpClient cliente, Guid processo)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri($"/api/selecao/processos-seletivos/{processo}/configuracao?versao=1", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        pedido.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.uniplus.configuracao-de-processo-seletivo.v1+json"));
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        return (JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!.AsObject(), resposta.Headers.ETag!.Tag);
    }
}
