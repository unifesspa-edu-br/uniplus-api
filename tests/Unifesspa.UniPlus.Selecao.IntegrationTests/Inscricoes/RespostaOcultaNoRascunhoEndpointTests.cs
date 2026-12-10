namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
public sealed class RespostaOcultaNoRascunhoEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Salvar_ValorAnteriorTrocadoPorTextoOculto_RemoveSomenteRespostaInvalida()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient client = host.CreateClient();
        Guid processoId = await PublicarAsync();
        JsonElement inicio = await InscricaoPelaBordaDeTeste.IniciarAsync(client, processoId);
        JsonElement anterior = await SalvarAsync(client, processoId, inicio, true, true);
        JsonElement salvo = await SalvarAsync(client, processoId, anterior, false, "texto inválido");
        JsonElement respostas = salvo.GetProperty("formulario").GetProperty("respostas");
        respostas.TryGetProperty("RESPOSTA_OCULTA", out _).Should().BeFalse();
        respostas.GetProperty("OUTRA_RESPOSTA_OCULTA").GetBoolean().Should().BeTrue();
        await ConferirBancoAsync(inicio.GetProperty("id").GetGuid(), removida: true);
    }

    [Fact]
    public async Task Salvar_ETagAntiga_RecusaSemGravar()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient client = host.CreateClient();
        Guid processoId = await PublicarAsync();
        JsonElement inicio = await InscricaoPelaBordaDeTeste.IniciarAsync(client, processoId);
        await SalvarAsync(client, processoId, inicio, true, true);
        using HttpResponseMessage resposta = await RequisitarAsync(client, processoId, inicio, false, "texto inválido");
        resposta.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be("uniplus.selecao.inscricao.precondicao_falhou");
        TextoSemTermosTecnicosDeTeste.Conferir(problema.GetProperty("title").GetString()!, "A inscrição foi alterada depois que você a abriu");
        TextoSemTermosTecnicosDeTeste.Conferir(problema.GetProperty("detail").GetString()!, "Recarregue a inscrição para ver a versão atual e refaça a alteração.");
        await ConferirBancoAsync(inicio.GetProperty("id").GetGuid(), removida: false);
    }

    private static async Task<JsonElement> SalvarAsync(HttpClient client, Guid processoId, JsonElement anterior, bool controle, object valor)
    {
        using HttpResponseMessage resposta = await RequisitarAsync(client, processoId, anterior, controle, valor);
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        return corpo;
    }

    private static Task<HttpResponseMessage> RequisitarAsync(HttpClient client, Guid processoId, JsonElement anterior, bool controle, object valor)
    {
        Dictionary<string, object> respostas = new()
        {
            ["PRECISA_ATENDIMENTO"] = controle,
            ["RESPOSTA_OCULTA"] = valor,
            ["OUTRA_RESPOSTA_OCULTA"] = true,
        };
        object corpo = new { respostas };
        return InscricaoPelaBordaDeTeste.EnviarAsync(client, HttpMethod.Put,
            $"/api/selecao/processos-seletivos/{processoId}/inscricao", "inscricao", corpo, anterior.GetProperty("eTag").GetString(), null);
    }

    private async Task ConferirBancoAsync(Guid id, bool removida)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        List<RespostaDaInscricaoRecord> linhas = await db.Set<RespostaDaInscricaoRecord>().AsNoTracking()
            .Where(r => r.InscricaoId == id && (r.DadoCodigo == "RESPOSTA_OCULTA" || r.DadoCodigo == "OUTRA_RESPOSTA_OCULTA"))
            .ToListAsync();
        linhas.Should().ContainSingle(r => r.DadoCodigo == "OUTRA_RESPOSTA_OCULTA" && r.ValorSimOuNao == true);
        linhas.Count(r => r.DadoCodigo == "RESPOSTA_OCULTA").Should().Be(removida ? 0 : 1);
        if (!removida) linhas.Single(r => r.DadoCodigo == "RESPOSTA_OCULTA").ValorSimOuNao.Should().BeTrue();
    }

    private WebApplicationFactory<HostAssemblyMarker> CriarHost() => fixture.Factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services => services.TrocarServicoDeTeste(
            ServiceDescriptor.Singleton<TimeProvider>(CenarioDeInscricaoPublicada.DentroDoPeriodo))));

    private async Task<Guid> PublicarAsync()
    {
        ProcessoSeletivo processo = RespostaOcultaNoSalvamentoDoRascunhoTests.Processo(nameof(RespostaOcultaNoRascunhoEndpointTests));
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(db, processo, relogio: CenarioDeInscricaoPublicada.DentroDoPeriodo);
        return processo.Id;
    }
}
