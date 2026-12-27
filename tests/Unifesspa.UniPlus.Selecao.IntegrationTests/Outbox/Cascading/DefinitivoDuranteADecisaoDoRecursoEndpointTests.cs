namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>A publicação do definitivo espera a decisão do recurso em andamento.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class DefinitivoDuranteADecisaoDoRecursoEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A publicação do definitivo espera a decisão do recurso e a leva em conta")]
    public async Task PublicacaoDuranteADecisao_EsperaOJulgamento()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(
            fixture, nameof(PublicacaoDuranteADecisao_EsperaOJulgamento));
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        await using AsyncServiceScope cenario = processo.Api.Services.CreateAsyncScope();
        CenarioDoJulgamentoEmCurso recurso = await DefinitivoEsperaOsRecursosEndpointTests.GravarCenarioDoRecursoAsync(
            processo, cenario.ServiceProvider);
        Guid julgamentoId = await recurso.AbrirAsync();
        await PrepararVotacaoAsync(recurso, julgamentoId);
        await using HostComRelogioAdiantavel depois = new(processo.Api);
        await depois.AvancarAteOFimDosPrazosAsync(processo.ProcessoId);
        Guid documento = await processo.DocumentoDoItemAsync();
        await using AsyncServiceScope escopo = processo.Api.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await banco.Database.BeginTransactionAsync();
        await escopo.ServiceProvider.GetRequiredService<IProcessoSeletivoRepository>().TravarSemImpedirLinhasFilhasAsync(processo.ProcessoId);
        await DecidirAsync(recurso, julgamentoId, banco);

        ProcessoComResultadosPreliminares adiante = processo.Por(depois.Client);
        Task<HttpResponseMessage> publicacao = PublicarProdutoDoEditalEndpointTests.PublicarAsync(
            adiante.Client, processo.ProcessoId, processo.Itens.DefinitivoDaFase, documento);
        await SessaoEsperandoBloqueio.AguardarPorQuemRetemAsync(
            banco.Database.GetConnectionString()!, ApoioDoBloqueioDaBanca.PidDoBackend(banco));
        await transacao.CommitAsync();
        using HttpResponseMessage resposta = await publicacao;
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        Guid definitivo = (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("atoId").GetGuid();

        await DefinitivoEsperaOsRecursosEndpointTests.ConferirPublicadoAsync(adiante, definitivo);
        JulgamentoDeRecurso lido = await recurso.LerAsync(julgamentoId);
        (lido.Decisao!.Sentido, lido.Decisao.MotivoId).Should().Be((SentidoDoMotivo.Desfavoravel, recurso.Motivo.Id));
    }

    private static async Task PrepararVotacaoAsync(CenarioDoJulgamentoEmCurso recurso, Guid id)
    {
        await recurso.PraticarAsync(id, recurso.Propor);
        await recurso.PraticarAsync(id, julgamento => recurso.Votar(julgamento, recurso.Presidencia, SentidoDoMotivo.Desfavoravel));
        await recurso.PraticarAsync(id, julgamento => recurso.Votar(julgamento, recurso.Integrante, SentidoDoMotivo.Desfavoravel));
        await recurso.PraticarAsync(id, recurso.Encerrar);
    }

    private static async Task DecidirAsync(CenarioDoJulgamentoEmCurso recurso, Guid id, UniPlusDbContext banco)
    {
        JulgamentosDeRecursoRepository repositorio = recurso.Repositorio(banco);
        JulgamentoDeRecurso julgamento = await recurso.ObterAsync(repositorio, id);
        recurso.Decidir(julgamento);
        await repositorio.PrepararGravacaoAsync(julgamento);
        await banco.SaveChangesAsync();
    }
}
