namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDeInscricaoPublicada;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.PublicacaoDoProcessoDeTeste;

[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class LimitesDasEscolhasConfiguradosEndpointTests(CascadingFixture fixture)
{
    private readonly string _dado = $"ESCOLHAS_{Guid.NewGuid():N}".ToUpperInvariant();

    [Fact]
    public async Task Envio_MinimoConfigurado_RecusaUmaEscolhaEAceitaDuas()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient client = host.CreateClient();
        (Guid id, ProcessoSeletivo processo) = await PrepararAsync(client, 2, null);
        JsonElement rascunho = await InscricaoPelaBordaDeTeste.IniciarAsync(client, id);
        await ConferirRecusaAsync(client, id, processo, rascunho, ["2024"], "uniplus.selecao.inscricao.quantidade_abaixo_do_minimo");
        await ConferirAceiteAsync(client, id, processo, rascunho);
    }

    [Fact]
    public async Task Envio_MaximoConfigurado_RecusaTresEscolhasEAceitaDuas()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient client = host.CreateClient();
        (Guid id, ProcessoSeletivo processo) = await PrepararAsync(client, null, 2);
        JsonElement rascunho = await InscricaoPelaBordaDeTeste.IniciarAsync(client, id);
        await ConferirRecusaAsync(client, id, processo, rascunho, ["2024", "2025", "2026"], "uniplus.selecao.inscricao.quantidade_acima_do_maximo");
        await ConferirAceiteAsync(client, id, processo, rascunho);
    }

    private WebApplicationFactory<HostAssemblyMarker> CriarHost() => fixture.Factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services =>
        {
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(DentroDoPeriodo));
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IConferenciaEnderecoGeo>(new FakeConferenciaEnderecoGeo()
                .ComMunicipio("1504208", "PA", "Marabá").ComCep("68500000", "1504208", "PA")));
        }));

    private async Task<(Guid, ProcessoSeletivo)> PrepararAsync(HttpClient client, int? minimo, int? maximo)
    {
        Guid id = await GravarProcessoAsync();
        await ConfigurarAsync(client, id, minimo, maximo);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ProcessoSeletivo processo = (await ProcessoSeletivoRepositoryDeTeste.Criar(db).ObterParaMutacaoAsync(id))!;
        await PublicarEDivulgarAsync(db, processo, processoJaGravado: true, relogio: DentroDoPeriodo);
        return (id, processo);
    }

    private async Task<Guid> GravarProcessoAsync()
    {
        DadoColetado campo = DadoColetadoDeTeste.Coletando(_dado, 2).DoTipo(TipoDeCampo.EscolhaMultipla)
            .ComRotulo("Escolhas do processo").ComOrigem(OrigemValoresColeta.OpcoesDoProcesso).NaSecao(FormularioDeTeste.Secao).Construir();
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nameof(LimitesDasEscolhasConfiguradosEndpointTests), camposAdicionais: [campo]);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        db.Add(CriarDado());
        await db.ProcessosSeletivos.AddAsync(processo);
        await db.SaveChangesAsync();
        await db.AprovarCatalogoAsync();
        return processo.Id;
    }

    private DadoCandidato CriarDado() => CriacaoDoDado.CriarDoAdministrador(
        new DescritivoDoDado(_dado, "Escolhas do processo", "Opções do processo para o teste."),
        new DefinicaoDoDado(TipoDoDado.Opcao, QuantidadeDeValores.VariosValores, FonteValoresDado.OpcoesDoProcesso,
            null, "RESULTADO_FINAL", EscopoDado.Candidato, ClassificacaoDeProtecao.Interno,
            "Escolhas do processo", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;

    private async Task ConfigurarAsync(HttpClient client, Guid id, int? minimo, int? maximo)
    {
        using HttpRequestMessage request = ProcessoSeletivoHttp.Requisicao(HttpMethod.Put, $"/api/selecao/processos-seletivos/{id}/dados/{_dado}/opcoes");
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString("N"));
        request.Content = JsonContent.Create(new { opcoes = new[] { new { codigo = "2024", rotulo = "Opção 2024" }, new { codigo = "2025", rotulo = "Opção 2025" }, new { codigo = "2026", rotulo = "Opção 2026" } }, quantidadeMinimaDeEscolhas = minimo, quantidadeMaximaDeEscolhas = maximo });
        using HttpResponseMessage resposta = await client.SendAsync(request);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private async Task ConferirRecusaAsync(HttpClient client, Guid id, ProcessoSeletivo processo, JsonElement rascunho, string[] escolhas, string codigo)
    {
        using HttpResponseMessage resposta = await EnviarAsync(client, id, processo, rascunho, escolhas);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        problema.RootElement.GetProperty("errors").EnumerateArray().Should().Contain(e => e.GetProperty("field").GetString() == _dado && e.GetProperty("code").GetString() == codigo);
    }

    private async Task ConferirAceiteAsync(HttpClient client, Guid id, ProcessoSeletivo processo, JsonElement rascunho)
    {
        using HttpResponseMessage resposta = await EnviarAsync(client, id, processo, rascunho, ["2024", "2025"]);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
    }

    private Task<HttpResponseMessage> EnviarAsync(HttpClient client, Guid id, ProcessoSeletivo processo, JsonElement rascunho, string[] escolhas) =>
        InscricaoPelaBordaDeTeste.EnviarAsync(client, HttpMethod.Post, $"/api/selecao/processos-seletivos/{id}/inscricao/envio", "recibo-da-inscricao",
            PedidoDeEnvio(processo, new Dictionary<string, JsonElement> { [_dado] = JsonSerializer.SerializeToElement(escolhas) }), rascunho.GetProperty("eTag").GetString(), null);
}
