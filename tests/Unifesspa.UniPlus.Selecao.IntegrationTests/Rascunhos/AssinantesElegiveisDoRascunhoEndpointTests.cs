namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class AssinantesElegiveisDoRascunhoEndpointTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData("", "uniplus.selecao.processo_seletivo.fase_sem_unidade_responsavel")]
    [InlineData(",\"unidadeResponsavelCodigo\":\"NAO-EXISTE\"", "uniplus.selecao.fase_cronograma.unidade_responsavel_nao_encontrada")]
    public async Task Listar_UnidadeAusenteOuDesconhecida_RetornaCodigoCorrespondente(string unidade, string codigo)
    {
        const string conta = "conta-ficticia-consulta";
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComTipoDeFase();
        ClienteDoRascunhoDeTeste cliente = new(fixture) { HostComGeoSubstituido = host };
        await cliente.ConcederAsync(conta, UnidadesDeTeste.Ceps.OrigemId);
        string documento = "{\"formato\":\"uniplus.selecao.configuracao\",\"versaoFormato\":1,\"identificacao\":{\"nome\":\"Processo fictício\",\"unidadeAdministradoraCodigo\":\"CEPS\"},\"cronograma\":{\"fases\":[{\"chave\":\"fase\",\"tipoFaseCodigo\":\"INSCRICAO\"" + unidade + "}]}}";
        Guid id = await cliente.CriarComDocumentoAsync(conta, documento);
        using HttpResponseMessage resposta = await cliente.EnviarAsync(conta, HttpMethod.Get, $"{ClienteDoRascunhoDeTeste.Rota}/{id}/fases/fase/assinantes-elegiveis");
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableContent);
        JsonElement corpo = await ClienteDoRascunhoDeTeste.Corpo(resposta);
        corpo.ToString().Should().Contain(codigo);
    }

    private WebApplicationFactory<HostAssemblyMarker> HostComTipoDeFase()
    {
        ITipoFaseReader tipos = Substitute.For<ITipoFaseReader>();
        tipos.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "INSCRICAO", "Inscrição", null, false, false, null, true, false, false, "NO_EDITAL")]);
        return fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton(tipos))));
    }
}
