namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;

using System.Net;
using System.Net.Http.Headers;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas.PedidosDaComposicao;

/// <summary>
/// A consulta de conta da portaria segue a unidade que a etapa declara para a análise. Só o que fica fora da API é simulado;
/// a recusa não chega ao provedor de identidade.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class ConsultaDeContaNaUnidadeDeclaradaEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Com a unidade declarada, só ela consulta a conta na portaria da análise da etapa; a da fase segue a da fase")]
    public async Task Consultar_ComUnidadeDeclarada_SoNaDeclarada()
    {
        await using ProcessoComUnidadeDasBancas processo = await ProcessoComUnidadeDasBancas.CriarAsync(fixture);
        await processo.DeclararUnidadeDasBancasAsync(UnidadesDeTeste.Cga);
        (Guid Etapa, Guid Fase) portarias = await CadastrarPortariasAsync(processo);
        ContasPorCpfSimulado contas = ContasInstitucionais();
        await using WebApplicationFactory<HostAssemblyMarker> api = ApiComIdentidadeSimulada(contas);

        (await ConsultarAsync(api, processo, portarias, UnidadesDeTeste.Ceps.OrigemId))
            .Should().Equal(HttpStatusCode.NotFound, HttpStatusCode.OK);
        (await ConsultarAsync(api, processo, portarias, Guid.CreateVersion7()))
            .Should().Equal(HttpStatusCode.Forbidden, HttpStatusCode.Forbidden);
        contas.CpfsConsultados.Should().ContainSingle("só a consulta na portaria da fase chegou ao provedor de identidade");
        (await ConsultarAsync(api, processo, portarias, UnidadesDeTeste.Cga.OrigemId))
            .Should().Equal(HttpStatusCode.OK, HttpStatusCode.NotFound);
    }

    private static ContasPorCpfSimulado ContasInstitucionais() => new()
    {
        Conta = new(TestAuthHandler.DefaultIssuer, "conta-procurada-ficticia", "Maria de Souza Ficticia", "maria.ficticia@unifesspa.edu.br"),
    };

    private static async Task<(Guid Etapa, Guid Fase)> CadastrarPortariasAsync(ProcessoComUnidadeDasBancas processo)
    {
        PortariaDeDesignacao daEtapa = await PortariasNoBancoDeTeste.CadastrarAsync(
            processo.Contexto, processo.ProcessoId, "91/2026", processo.Heteroidentificacao.BancaId);
        PortariaDeDesignacao daFase = await PortariasNoBancoDeTeste.CadastrarAsync(
            processo.Contexto, processo.ProcessoId, "92/2026", processo.BancaDaFase.BancaId);

        return (daEtapa.Id, daFase.Id);
    }

    private WebApplicationFactory<HostAssemblyMarker> ApiComIdentidadeSimulada(ContasPorCpfSimulado contas) =>
        fixture.Factory.WithWebHostBuilder(construtor => construtor.ConfigureTestServices(servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ILimiteDeConsultasDeConta>(new LimiteDeConsultasSimulado()));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IContasPorCpf>(contas));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito>(new RegistroDaConsultaObservado()));
        }));

    private static async Task<HttpStatusCode[]> ConsultarAsync(WebApplicationFactory<HostAssemblyMarker> api,
        ProcessoComUnidadeDasBancas processo, (Guid Etapa, Guid Fase) portarias, Guid unidade)
    {
        string conta = await NovaContaNaUnidadeAsync(api.Services, unidade);
        using HttpClient cliente = api.CreateClient();

        return
        [
            await SituacaoAsync(cliente, processo.ProcessoId, portarias.Etapa, conta),
            await SituacaoAsync(cliente, processo.ProcessoId, portarias.Fase, conta),
        ];
    }

    private static async Task<HttpStatusCode> SituacaoAsync(HttpClient cliente, Guid processoId, Guid portariaId, string conta)
    {
        string endereco = $"/api/selecao/processos-seletivos/{processoId}/portarias/{portariaId}/consulta-de-conta";
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(endereco, UriKind.Relative))
        {
            Content = ConsultaDeContaNoHost.Json(ConsultaDeContaNoHost.CorpoDoPedido),
        };
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);

        return resposta.StatusCode;
    }
}
