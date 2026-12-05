namespace Unifesspa.UniPlus.Host.IntegrationTests.Pedidos;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Unifesspa.UniPlus.Autorizacao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;

[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class ConsultaDaConcessaoComAceitePendenteNoHostTests : IAsyncLifetime
{
    private static readonly PedidosDeConcessaoTestBase.Persona PessoaComAcesso = new("pessoa.consulta", "Pessoa Consulta", "pessoa.consulta@uniplus-test.local");
    private readonly MonolitoDaInstalacaoFixture _fixture;
    private readonly LeiturasDaTabela _leituras = new(TabelasDeAutorizacao.Concessoes);
    private readonly WebApplicationFactory<HostAssemblyMarker> _host;
    private Guid _concessao;

    public ConsultaDaConcessaoComAceitePendenteNoHostTests(MonolitoDaInstalacaoFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        _fixture = fixture;
        _host = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(_leituras));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(CenarioDaRecusaAntesDaLeitura.Relogio));
        }));
    }

    public async Task InitializeAsync()
    {
        await TermoNoHostDeTeste.ReiniciarAsync(_fixture.Factory.Services);
        _concessao = await CenarioDaRecusaAntesDaLeitura.ConcederAsync(_fixture.Factory.Services, PessoaComAcesso);
        await CenarioDaRecusaAntesDaLeitura.PublicarTermoAsync(_fixture.Factory.Services);
    }

    public async Task DisposeAsync()
    {
        await _host.DisposeAsync();
        await TermoNoHostDeTeste.ReiniciarAsync(_fixture.Factory.Services);
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Concessoes.Where(c => c.Id == _concessao).ExecuteDeleteAsync();
    }

    [Fact(DisplayName = "A consulta de concessão com aceite pendente recusa antes da leitura")]
    public async Task Obter_ComAceitePendente_RecusaSemLerConcessao()
    {
        using HttpClient pessoa = CenarioDaRecusaAntesDaLeitura.Cliente(_host.CreateClient(), PessoaComAcesso);
        _leituras.IdDaEntidade = _concessao;
        _leituras.Zerar();
        using HttpResponseMessage resposta = await pessoa.GetAsync($"/api/autorizacao/concessoes/{_concessao}");
        await CenarioDaRecusaAntesDaLeitura.ConferirRecusaAsync(resposta);
        string corpo = await resposta.Content.ReadAsStringAsync();
        corpo.Should().NotContain(_concessao.ToString()).And.NotContain(PessoaComAcesso.Email)
            .And.NotContain(PessoaComAcesso.Nome);
        _leituras.TotalDaEntidade.Should().Be(0);
    }

    [Fact(DisplayName = "A consulta de concessão com aceite registrado lê e devolve a concessão")]
    public async Task Obter_ComAceiteRegistrado_LeEDevolveConcessao()
    {
        using HttpClient pessoa = CenarioDaRecusaAntesDaLeitura.Cliente(_host.CreateClient(), PessoaComAcesso);
        await AceitesNoHostDeTeste.RegistrarSePendenteAsync(pessoa);
        _leituras.IdDaEntidade = _concessao;
        _leituras.Zerar();
        using HttpResponseMessage resposta = await pessoa.GetAsync($"/api/autorizacao/concessoes/{_concessao}");
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        (await resposta.Content.ReadAsStringAsync()).Should().Contain(_concessao.ToString());
        _leituras.Total.Should().BeGreaterThan(0);
        _leituras.TotalDaEntidade.Should().BeGreaterThan(0);
    }
}
