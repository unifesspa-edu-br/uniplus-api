namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Portarias;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class InclusaoComLimiteRealEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Incluir_ComChaveDeIdempotenciaELimiteReal_GravaPessoa()
    {
        await ReservaComTransacaoAbertaTests.ExigirSenhaAsync(fixture.ConnectionString);
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => ProcessoComUnidadeDasBancas.CriarContexto(fixture.ConnectionString), diasDeVigencia: 3650);
        await using PortariaNoHost host = new(fixture, UsarLimiteReal);
        string conta = await host.ContaNaUnidadeAsync(UnidadesDeTeste.Ceps.OrigemId);
        VinculosDaBanca banca = await c.BancaDaEtapaAsync();
        PortariaDeDesignacao portaria = await PortariasNoBancoDeTeste.CadastrarAsync(c.Contexto, c.ProcessoId, "90/2026", banca.BancaId);
        (Guid Id, string ETag) termo = await host.AbrirTermoAsync(c.ProcessoId, portaria.Id, conta);
        await host.ExigirAsync(HttpMethod.Post, c.ProcessoId, $"portarias/{portaria.Id}/pessoas", conta, PortariaNoHost.PedidoDeInclusao(termo));
        (await ApoioDaPortariaConcorrente.LerAsync(c.Contexto, portaria.Id)).Pessoas.Should().ContainSingle();
    }

    private static void UsarLimiteReal(IServiceCollection servicos) =>
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped<ILimiteDeConsultasDeConta>(
            static sp => sp.GetRequiredService<LimiteDeConsultasDeContaNoPostgres>()));
}
