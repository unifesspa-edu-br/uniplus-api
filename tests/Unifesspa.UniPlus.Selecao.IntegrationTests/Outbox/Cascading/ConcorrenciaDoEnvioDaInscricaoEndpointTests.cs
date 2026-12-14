namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(ColecaoInstantesEmResiduo.Name)]
public sealed class ConcorrenciaDoEnvioDaInscricaoEndpointTests(InstantesEmResiduoFixture fixture)
{
    private readonly ApoioDaInscricaoEnviadaNoEndpoint _apoio = new(fixture);

    [Fact]
    public async Task Enviar_InicioDeArquivoConcorrente_RecusaSemNovoComprovante()
    {
        (Guid processo, Guid exigencia) = await _apoio.PrepararInscricaoEnviadaAsync();
        using HttpResponseMessage leitura = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Get, processo, null, true);
        using JsonDocument json = JsonDocument.Parse(await leitura.Content.ReadAsStringAsync());
        object pedido = InscricaoPelaBordaDeTeste.PedidoDeEnvio(json.RootElement);
        await ConferirDisputaAsync(processo, exigencia, pedido, leitura.Headers.ETag!.Tag);
        NumeroDeComprovantes(processo).Should().Be(1);
    }

    private async Task ConferirDisputaAsync(Guid processo, Guid exigencia, object pedido, string etag)
    {
        PausaNoAvancoDaRevisao pausa = new();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComPausa(pausa);
        Task<HttpResponseMessage> envio = _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Post, processo, pedido, true, etag, "/envio", host);
        try
        {
            await pausa.Aguardando.WaitAsync(ApoioDaInscricaoEnviadaNoEndpoint.PrazoDaConcorrencia);
            using HttpResponseMessage inicio = await _apoio.Processo.IniciarAsync(processo, exigencia).WaitAsync(ApoioDaInscricaoEnviadaNoEndpoint.PrazoDaConcorrencia);
            inicio.StatusCode.Should().Be(HttpStatusCode.Created, await inicio.Content.ReadAsStringAsync());
            pausa.Liberar();
            using HttpResponseMessage resultado = await envio.WaitAsync(ApoioDaInscricaoEnviadaNoEndpoint.PrazoDaConcorrencia);
            resultado.StatusCode.Should().Be(HttpStatusCode.Conflict, await resultado.Content.ReadAsStringAsync());
        }
        finally { pausa.Liberar(); }
    }

    private WebApplicationFactory<HostAssemblyMarker> HostComPausa(PausaNoAvancoDaRevisao pausa) =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(pausa));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IConferenciaEnderecoGeo>(new FakeConferenciaEnderecoGeo()
                .ComMunicipio("1504208", "PA", "Marabá").ComCep("68500000", "1504208", "PA")));
        }));

    private int NumeroDeComprovantes(Guid processo)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = db.Inscricoes.Single(i => i.ProcessoSeletivoId == processo).Id;
        return db.ComprovantesInscricao.Count(c => c.InscricaoId == inscricao);
    }
}
