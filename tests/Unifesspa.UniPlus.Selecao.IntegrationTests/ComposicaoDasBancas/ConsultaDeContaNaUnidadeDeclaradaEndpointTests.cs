namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas.PedidosDaComposicao;

/// <summary>
/// A consulta de conta para designar segue a unidade que a etapa declara. Só o que fica fora da API é simulado; a recusa não chega
/// ao provedor de identidade.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class ConsultaDeContaNaUnidadeDeclaradaEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Com a unidade declarada, só ela consulta a conta para a banca da etapa; a banca da fase segue a da fase")]
    public async Task Consultar_ComUnidadeDeclarada_SoNaDeclarada()
    {
        await using ProcessoComUnidadeDasBancas processo = await ProcessoComUnidadeDasBancas.CriarAsync(fixture);
        await processo.DeclararUnidadeDasBancasAsync(UnidadesDeTeste.Cga);
        ContasPorCpfSimulado contas = new();
        await using WebApplicationFactory<HostAssemblyMarker> api = ApiComIdentidadeSimulada(contas);

        (await ConsultarNaEtapaENaFaseAsync(api, processo, UnidadesDeTeste.Ceps.OrigemId)).Should().Equal(HttpStatusCode.NotFound, HttpStatusCode.OK);
        (await ConsultarNaEtapaENaFaseAsync(api, processo, Guid.CreateVersion7())).Should().Equal(HttpStatusCode.NotFound, HttpStatusCode.NotFound);
        contas.CpfsConsultados.Should().ContainSingle("só a consulta na banca da fase chegou ao provedor de identidade");
        (await ConsultarNaEtapaENaFaseAsync(api, processo, UnidadesDeTeste.Cga.OrigemId)).Should().Equal(HttpStatusCode.OK, HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "Sem unidade declarada, a unidade da fase consulta a conta para as bancas da etapa e da fase")]
    public async Task Consultar_SemUnidadeDeclarada_NaUnidadeDaFase()
    {
        await using ProcessoComUnidadeDasBancas processo = await ProcessoComUnidadeDasBancas.CriarAsync(fixture);
        await using WebApplicationFactory<HostAssemblyMarker> api = ApiComIdentidadeSimulada(new());

        (await ConsultarNaEtapaENaFaseAsync(api, processo, UnidadesDeTeste.Ceps.OrigemId)).Should().Equal(HttpStatusCode.OK, HttpStatusCode.OK);
        (await ConsultarNaEtapaENaFaseAsync(api, processo, UnidadesDeTeste.Cga.OrigemId)).Should().Equal(HttpStatusCode.NotFound, HttpStatusCode.NotFound);
    }

    private WebApplicationFactory<HostAssemblyMarker> ApiComIdentidadeSimulada(ContasPorCpfSimulado contas) =>
        fixture.Factory.WithWebHostBuilder(construtor => construtor.ConfigureTestServices(servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ILimiteDeConsultasDeConta>(new LimiteDeConsultasSimulado()));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IContasPorCpf>(contas));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito>(new RegistroDaConsultaObservado()));
        }));

    private static async Task<HttpStatusCode[]> ConsultarNaEtapaENaFaseAsync(
        WebApplicationFactory<HostAssemblyMarker> api, ProcessoComUnidadeDasBancas processo, Guid unidade)
    {
        string conta = await NovaContaNaUnidadeAsync(api.Services, unidade);
        object corpo = new { cpf = ConsultaDeContaNoHost.CpfFicticio };
        using HttpClient cliente = api.CreateClient();

        return
        [
            await SituacaoDaRespostaAsync(cliente, processo.ProcessoId, new(HttpMethod.Post, processo.Heteroidentificacao, "consulta-de-conta", corpo), conta),
            await SituacaoDaRespostaAsync(cliente, processo.ProcessoId, new(HttpMethod.Post, processo.BancaDaFase, "consulta-de-conta", corpo), conta),
        ];
    }
}
