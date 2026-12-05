namespace Unifesspa.UniPlus.Host.IntegrationTests.Pedidos;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Infrastructure.Persistence;

[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class DecisaoDoPedidoComAceitePendenteNoHostTests : IAsyncLifetime
{
    private static readonly PedidosDeConcessaoTestBase.Persona PrimeiroGestorInstalado = new("gestor.recusa", "Gestor Recusa", "gestor.recusa@uniplus-test.local");
    private static readonly PedidosDeConcessaoTestBase.Persona SegundoGestorInstalado = new("gestora.recusa", "Gestora Recusa", "gestora.recusa@uniplus-test.local");
    private readonly MonolitoDaInstalacaoFixture _fixture;
    private readonly LeiturasDaTabela _leituras = new(TabelasDeAutorizacao.PedidosDeConcessao, "anexos_do_pedido",
        "trocas_de_versao_do_pedido", "decisoes_do_pedido", "aceites_do_termo");
    private readonly WebApplicationFactory<HostAssemblyMarker> _host;
    private Guid _pedido;
    private Guid _instalacao;
    private Guid _perfil;
    private Guid _unidade;

    public DecisaoDoPedidoComAceitePendenteNoHostTests(MonolitoDaInstalacaoFixture fixture)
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
        _instalacao = await CenarioDaRecusaAntesDaLeitura.InstalarGestoresAsync(_fixture.Factory.Services, PrimeiroGestorInstalado, SegundoGestorInstalado);
        (_pedido, _perfil, _unidade) = await CenarioDaRecusaAntesDaLeitura.CriarPedidoAsync(_fixture.Factory.Services);
        await CenarioDaRecusaAntesDaLeitura.PublicarTermoAsync(_fixture.Factory.Services);
    }

    public async Task DisposeAsync()
    {
        try
        {
            await _host.DisposeAsync();
        }
        finally
        {
            await LimparDadosAsync();
        }
    }

    private async Task LimparDadosAsync()
    {
        await TermoNoHostDeTeste.ReiniciarAsync(_fixture.Factory.Services);
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await banco.DecisoesDosPedidos.Where(d => d.PedidoId == _pedido).ExecuteDeleteAsync();
        await banco.Concessoes.Where(c => c.OrigemTipo == TipoDeOrigem.Pedido && c.OrigemId == _pedido).ExecuteDeleteAsync();
        await banco.Pedidos.Where(p => p.Id == _pedido).ExecuteDeleteAsync();
        await banco.Concessoes.Where(c => c.OrigemTipo == TipoDeOrigem.Instalacao && c.OrigemId == _instalacao).ExecuteDeleteAsync();
        await banco.Instalacoes.Where(i => i.Id == _instalacao).ExecuteDeleteAsync();
        await LimparPerfilEUnidadeAsync(banco);
    }

    private async Task LimparPerfilEUnidadeAsync(UniPlusDbContext banco)
    {
        IQueryable<Guid> versoes = banco.VersoesDosPerfis.Where(v => v.PerfilId == _perfil).Select(v => v.Id);
        await banco.DecisoesDasVersoes.Where(d => versoes.Contains(d.VersaoId)).ExecuteDeleteAsync();
        await banco.RecalculosDasAprovacoes.Where(r => versoes.Contains(r.VersaoId)).ExecuteDeleteAsync();
        await banco.VigenciasDosPerfis.Where(v => v.PerfilId == _perfil).ExecuteDeleteAsync();
        await banco.VersoesDosPerfis.Where(v => v.PerfilId == _perfil).ExecuteDeleteAsync();
        await banco.Perfis.Where(p => p.Id == _perfil).ExecuteDeleteAsync();
        await banco.UnidadesIdentificadoresHistorico.Where(h => h.UnidadeId == _unidade).ExecuteDeleteAsync();
        await banco.Unidades.Where(u => u.Id == _unidade).ExecuteDeleteAsync();
    }

    [Fact(DisplayName = "O gestor instalado sem aceite não lê o pedido ao tentar aprová-lo")]
    public async Task Aprovar_GestorInstaladoSemAceite_RecusaSemLerOuAlterarPedido()
    {
        SituacaoDoPedido antes = await CenarioDaRecusaAntesDaLeitura.SituacaoAsync(_fixture.Factory.Services, _pedido);
        using HttpClient gestor = CenarioDaRecusaAntesDaLeitura.Cliente(_host.CreateClient(), PrimeiroGestorInstalado);
        _leituras.IdDaEntidade = _pedido;
        _leituras.Zerar();
        using HttpResponseMessage resposta = await PedidosDeConcessaoTestBase.EnviarAsync(gestor, HttpMethod.Post, $"/api/autorizacao/pedidos-de-concessao/{_pedido}/aprovacoes");
        await CenarioDaRecusaAntesDaLeitura.ConferirRecusaAsync(resposta);
        _leituras.Comandos.Should().ContainSingle().Which.Should().Match<string>(sql => ClassificadorDeLeituras.ConsultaDeExistencia(sql));
        (await CenarioDaRecusaAntesDaLeitura.SituacaoAsync(_fixture.Factory.Services, _pedido)).Should().Be(antes);
    }

    [Fact(DisplayName = "O gestor com aceite registrado lê o pedido ao aprová-lo")]
    public async Task Aprovar_GestorComAceiteRegistrado_LePedido()
    {
        using HttpClient gestor = CenarioDaRecusaAntesDaLeitura.Cliente(_host.CreateClient(), PrimeiroGestorInstalado);
        await AceitesNoHostDeTeste.RegistrarSePendenteAsync(gestor);
        _leituras.IdDaEntidade = _pedido;
        _leituras.Zerar();
        using HttpResponseMessage resposta = await PedidosDeConcessaoTestBase.EnviarAsync(gestor, HttpMethod.Post, $"/api/autorizacao/pedidos-de-concessao/{_pedido}/aprovacoes");
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        _leituras.Comandos.Should().Contain(sql => sql.Contains("pedidos_de_concessao", StringComparison.OrdinalIgnoreCase)
            && !ClassificadorDeLeituras.ConsultaDeExistencia(sql));
    }
    [Fact(DisplayName = "O gestor sem aceite não lê o pedido ao tentar recusá-lo")]
    public async Task Recusar_GestorSemAceite_ConsultaSomenteExistencia()
    {
        using HttpClient gestor = CenarioDaRecusaAntesDaLeitura.Cliente(_host.CreateClient(), PrimeiroGestorInstalado);
        _leituras.Zerar();
        using HttpResponseMessage resposta = await PedidosDeConcessaoTestBase.EnviarAsync(gestor, HttpMethod.Post,
            $"/api/autorizacao/pedidos-de-concessao/{_pedido}/recusa", new { motivo = "Não atende ao perfil." });
        await CenarioDaRecusaAntesDaLeitura.ConferirRecusaAsync(resposta);
        _leituras.Comandos.Should().ContainSingle().Which.Should().Match<string>(sql => ClassificadorDeLeituras.ConsultaDeExistencia(sql));
    }

}
