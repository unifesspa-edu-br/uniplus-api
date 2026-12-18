namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.Parecer;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
public sealed class RecusasDoParecerEndpointTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData("texto", "texto_nao_admitido_no_deferimento")]
    [InlineData("lote", "indeferimento_em_lote")]
    [InlineData("repetidas", "inscricoes_repetidas")]
    [InlineData("vazio", "sem_inscricoes")]
    [InlineData("limite", "lote_acima_do_limite")]
    [InlineData("resultado", "resultado_invalido")]
    [InlineData("sentido", "motivo_com_sentido_incompativel")]
    [InlineData("nao_escolhido", "motivo_nao_aceito")]
    [InlineData("indisponivel", "inscricao_nao_disponivel")]
    public async Task Decidir_DeclaracaoOuInscricaoInvalida_RecusaSemGravar(string caso, string codigo)
    {
        await using CenarioDoParecerDaBanca c = await CenarioDoParecerDaBanca.CriarAsync(fixture, CriarContexto);
        Guid id = (await c.CriarInscricoesAsync(1)).Single();
        string pedido = Pedido(c, id, caso);
        using HttpResponseMessage resposta = await c.PostarAsync(pedido, Guid.NewGuid().ToString());
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain(codigo);
        if (caso == "indisponivel") corpo.Should().Contain("inscricaoIds[0]");
        (await c.LerDecisoesAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Decidir_RecusasIndependentes_RetornaTodasSemGravar()
    {
        await using CenarioDoParecerDaBanca c = await CenarioDoParecerDaBanca.CriarAsync(fixture, CriarContexto);
        string pedido = JsonSerializer.Serialize(new { resultado = "INVALIDO", motivoId = c.MotivoFavoravelId, inscricaoIds = Array.Empty<Guid>() });
        using HttpResponseMessage resposta = await c.PostarAsync(pedido, Guid.NewGuid().ToString());
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain("resultado_invalido").And.Contain("sem_inscricoes");
        (await c.LerDecisoesAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Decidir_ParecerRepetido_RecusaSemNovaDecisao()
    {
        await using CenarioDoParecerDaBanca c = await CenarioDoParecerDaBanca.CriarAsync(fixture, CriarContexto);
        Guid id = (await c.CriarInscricoesAsync(1)).Single();
        const string texto = "Fundamentação fictícia reservada";
        string pedido = JsonSerializer.Serialize(new { resultado = "INDEFERIDA", motivoId = c.MotivoDesfavoravelId, inscricaoIds = new[] { id }, textoComplementar = texto });
        using HttpResponseMessage primeira = await c.PostarAsync(pedido, Guid.NewGuid().ToString());
        using HttpResponseMessage segunda = await c.PostarAsync(pedido, Guid.NewGuid().ToString());
        primeira.StatusCode.Should().Be(HttpStatusCode.OK);
        segunda.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await primeira.Content.ReadAsStringAsync()).Should().NotContain(texto);
        (await segunda.Content.ReadAsStringAsync()).Should().Contain("parecer_repetido").And.NotContain(texto);
        (await c.LerDecisoesAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task Decidir_MesmaChaveEMesmoCorpo_ReproduzReciboSemNovaDecisao()
    {
        await using CenarioDoParecerDaBanca c = await CenarioDoParecerDaBanca.CriarAsync(fixture, CriarContexto);
        Guid id = (await c.CriarInscricoesAsync(1)).Single();
        string pedido = Pedido(c, id, "normal");
        string chave = Guid.NewGuid().ToString();
        using HttpResponseMessage primeira = await c.PostarAsync(pedido, chave);
        using HttpResponseMessage segunda = await c.PostarAsync(pedido, chave);
        primeira.StatusCode.Should().Be(HttpStatusCode.OK);
        segunda.StatusCode.Should().Be(HttpStatusCode.OK);
        (await segunda.Content.ReadAsStringAsync()).Should().Be(await primeira.Content.ReadAsStringAsync());
        (await c.LerDecisoesAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task Decidir_MesmaChaveComCorpoDiferente_RecusaSemNovaDecisao()
    {
        await using CenarioDoParecerDaBanca c = await CenarioDoParecerDaBanca.CriarAsync(fixture, CriarContexto);
        Guid id = (await c.CriarInscricoesAsync(1)).Single();
        string chave = Guid.NewGuid().ToString();
        using HttpResponseMessage primeira = await c.PostarAsync(Pedido(c, id, "normal"), chave);
        using HttpResponseMessage segunda = await c.PostarAsync(Pedido(c, id, "resultado"), chave);
        primeira.StatusCode.Should().Be(HttpStatusCode.OK);
        segunda.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await segunda.Content.ReadAsStringAsync()).Should().Contain("uniplus.idempotency.body_mismatch");
        (await c.LerDecisoesAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task Decidir_SemChave_RecusaSemGravar()
    {
        await using CenarioDoParecerDaBanca c = await CenarioDoParecerDaBanca.CriarAsync(fixture, CriarContexto);
        Guid id = (await c.CriarInscricoesAsync(1)).Single();
        using HttpResponseMessage resposta = await c.PostarAsync(Pedido(c, id, "normal"), null);
        resposta.StatusCode.Should().BeOneOf(HttpStatusCode.BadRequest, HttpStatusCode.UnprocessableEntity);
        (await c.LerDecisoesAsync()).Should().BeEmpty();
    }

    private static string Pedido(CenarioDoParecerDaBanca c, Guid id, string caso)
    {
        Guid[] ids = caso switch
        {
            "vazio" => [],
            "limite" => [.. Enumerable.Range(0, 1001).Select(_ => Guid.NewGuid())],
            "lote" => [id, Guid.NewGuid()],
            "repetidas" => [id, id],
            "indisponivel" => [Guid.NewGuid()],
            _ => [id]
        };
        string resultado = caso switch { "texto" => "DEFERIDA", "resultado" => "INVALIDO", _ => "INDEFERIDA" };
        Guid motivo = caso switch { "texto" or "sentido" => c.MotivoFavoravelId, "nao_escolhido" => c.MotivoNaoEscolhidoId, _ => c.MotivoDesfavoravelId };
        return JsonSerializer.Serialize(new { resultado, motivoId = motivo, inscricaoIds = ids, textoComplementar = caso == "texto" ? "Texto fictício" : null });
    }

    private UniPlusDbContext CriarContexto()
    {
        DbContextOptions<MonolitoDbContext> options = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention()
            .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System, userContext: null),
                new AuditableInterceptor(TimeProvider.System, userContext: null)).Options;
        return new MonolitoDbContext(options);
    }
}
