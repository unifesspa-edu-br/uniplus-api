namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDeInscricaoPublicada;
using static ProcessosDeInscricaoDeTeste;
using static PublicacaoDoProcessoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class RecusasDaListaDeEsperaEndpointTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData(false, "uniplus.selecao.inscricao.lista_de_espera_nao_prevista")]
    [InlineData(true, "uniplus.selecao.inscricao.lista_de_espera_fora_das_opcoes")]
    public async Task Enviar_IndicacaoInvalida_Retorna422NoCampo(bool indica, string codigo)
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient cliente = host.CreateClient();
        ProcessoSeletivo processo = await PublicarAsync(indica);
        JsonElement rascunho = await InscricaoPelaBordaDeTeste.IniciarAsync(cliente, processo.Id);
        Guid escolha = indica ? Guid.CreateVersion7() : processo.DistribuicaoVagas.Single().OfertaCursoOrigemId;
        InscricaoRequest pedido = PedidoDeEnvio(processo, new Dictionary<string, JsonElement>()) with { OfertaCursoListaDeEsperaId = escolha };
        using HttpResponseMessage resposta = await InscricaoPelaBordaDeTeste.EnviarAsync(cliente, HttpMethod.Post,
            $"/api/selecao/processos-seletivos/{processo.Id}/inscricao/envio", "recibo-da-inscricao", pedido, rascunho.GetProperty("eTag").GetString(), null);
        string corpo = await resposta.Content.ReadAsStringAsync();

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        problema.RootElement.GetProperty("errors").EnumerateArray().Should().Contain(e =>
            e.GetProperty("field").GetString() == "ofertaCursoListaDeEsperaId" && e.GetProperty("code").GetString() == codigo);
    }

    [Fact]
    public async Task Salvar_DepoisDoEncerramento_RecusaForaDoPeriodo()
    {
        ProcessoSeletivo processo = await PublicarAsync(true);
        await using WebApplicationFactory<HostAssemblyMarker> aberto = CriarHost();
        using HttpClient clienteAberto = aberto.CreateClient();
        JsonElement rascunho = await InscricaoPelaBordaDeTeste.IniciarAsync(clienteAberto, processo.Id);
        await using WebApplicationFactory<HostAssemblyMarker> fechado = CriarHost(new RelogioFixo(new DateTimeOffset(2026, 2, 2, 12, 0, 0, TimeSpan.Zero)));
        using HttpClient clienteFechado = fechado.CreateClient();
        Guid oferta = processo.DistribuicaoVagas.Single().OfertaCursoOrigemId;
        InscricaoRequest pedido = PedidoDeEnvio(processo, new Dictionary<string, JsonElement>()) with { OfertaCursoListaDeEsperaId = oferta };
        using HttpResponseMessage resposta = await InscricaoPelaBordaDeTeste.EnviarAsync(clienteFechado, HttpMethod.Put,
            $"/api/selecao/processos-seletivos/{processo.Id}/inscricao", "inscricao", pedido, rascunho.GetProperty("eTag").GetString(), null);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain("uniplus.selecao.inscricao.fora_do_periodo");
    }

    private async Task<ProcessoSeletivo> PublicarAsync(bool indica)
    {
        ProcessoSeletivo processo = NovoProcessoDeInscricao("Processo fictício para recusa de lista de espera");
        processo.DefinirOpcoesDeCurso(new(1, indica)).IsSuccess.Should().BeTrue();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await PublicarEDivulgarAsync(db, processo, relogio: DentroDoPeriodo);
        return processo;
    }

    private WebApplicationFactory<HostAssemblyMarker> CriarHost(TimeProvider? relogio = null) => fixture.Factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(relogio ?? DentroDoPeriodo));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IConferenciaEnderecoGeo>(new FakeConferenciaEnderecoGeo()
                .ComMunicipio("1504208", "PA", "Marabá").ComCep("68500000", "1504208", "PA")));
        }));
}
