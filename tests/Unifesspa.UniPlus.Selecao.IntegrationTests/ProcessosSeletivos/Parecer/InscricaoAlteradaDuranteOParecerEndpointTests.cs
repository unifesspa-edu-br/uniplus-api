namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.Parecer;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using JasperFx.CodeGeneration;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Wolverine;

/// <summary>
/// O parecer da banca quando uma inscrição muda depois de lida: o conflito só aparece depois de salvas as decisões, e a transação do pedido
/// precisa desfazer todas.
/// </summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class InscricaoAlteradaDuranteOParecerEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Se uma das inscrições mudou depois de lida, nenhuma decisão nem revisão fica gravada, e o pedido repetido com a mesma chave decide")]
    public async Task Decidir_UmaInscricaoMudou_DesfazTudoEPodeSerRepetido()
    {
        await using CenarioDoParecerDaBanca c = await CenarioDoParecerDaBanca.CriarAsync(fixture, CriarContexto);
        IReadOnlyList<Guid> ids = await c.CriarInscricoesAsync(2);
        string pedido = JsonSerializer.Serialize(new { resultado = "DEFERIDA", motivoId = c.MotivoFavoravelId, inscricaoIds = ids });
        string chave = Guid.NewGuid().ToString();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComRevisoesLidas(new() { [ids[0]] = 1, [ids[1]] = 7 });

        (await CodigoAsync(await c.PostarAsync(pedido, chave, host), HttpStatusCode.Conflict)).Should().Be("uniplus.concorrencia.conflito");
        (await c.LerDecisoesAsync()).Should().BeEmpty();
        (await RevisoesAsync(ids)).Should().Equal(1, 1);

        await CodigoAsync(await c.PostarAsync(pedido, chave), HttpStatusCode.OK);
        (await c.LerDecisoesAsync()).Should().HaveCount(2);
    }

    private static async Task<string?> CodigoAsync(HttpResponseMessage resposta, HttpStatusCode esperado)
    {
        using (resposta)
        {
            string corpo = await resposta.Content.ReadAsStringAsync();
            resposta.StatusCode.Should().Be(esperado, corpo);
            using JsonDocument json = JsonDocument.Parse(corpo);
            return json.RootElement.TryGetProperty("code", out JsonElement codigo) ? codigo.GetString() : null;
        }
    }

    private async Task<List<int>> RevisoesAsync(IReadOnlyList<Guid> ids)
    {
        await using UniPlusDbContext banco = CriarContexto();
        return await banco.Inscricoes.Where(i => ids.Contains(i.Id)).Select(static i => i.Revisao).ToListAsync();
    }

    // O código que o Wolverine compila antes, com o Host, já cria os serviços originais: aqui ele é gerado de novo, com o trocado.
    private WebApplicationFactory<HostAssemblyMarker> HostComRevisoesLidas(Dictionary<Guid, int> revisoes) =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped<IGravacaoDosDadosCalculados>(
                escopo => new GravacaoComRevisoesLidas(ActivatorUtilities.CreateInstance<GravacaoDosDadosCalculados>(escopo), revisoes)));
            servicos.ConfigureWolverine(static opcoes => opcoes.CodeGeneration.TypeLoadMode = TypeLoadMode.Dynamic);
        }));

    private UniPlusDbContext CriarContexto()
    {
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention()
            .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System, userContext: null),
                new AuditableInterceptor(TimeProvider.System, userContext: null)).Options;
        return new MonolitoDbContext(opcoes);
    }

    // A inscrição semeada não tem dado calculado a gravar: as revisões que teriam sido lidas vêm do teste, e o avanço é o de verdade.
    private sealed class GravacaoComRevisoesLidas(IGravacaoDosDadosCalculados gravacao, Dictionary<Guid, int> revisoes) : IGravacaoDosDadosCalculados
    {
        public Task<IReadOnlyDictionary<Guid, int>> PrepararAsync(
            IReadOnlyList<DadoCalculadoAGravar> calculados, DateTimeOffset instante, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, int>>(revisoes);

        public Task<bool> TentarAvancarRevisoesAsync(IReadOnlyDictionary<Guid, int> revisoesLidas, CancellationToken cancellationToken = default) =>
            gravacao.TentarAvancarRevisoesAsync(revisoesLidas, cancellationToken);
    }
}
