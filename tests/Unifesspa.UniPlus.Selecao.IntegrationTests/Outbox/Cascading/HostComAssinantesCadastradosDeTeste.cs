namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

/// <summary>
/// O host em que só as contas informadas constam do cadastro de assinantes, ativas, com aceite vigente e com autoridade pela unidade
/// informada.
/// </summary>
internal static class HostComAssinantesCadastradosDeTeste
{
    internal static WebApplicationFactory<HostAssemblyMarker> Criar(WebApplicationFactory<HostAssemblyMarker> hostBase, Guid unidade, params string[] contas)
    {
        IAssinanteReader assinantes = Substitute.For<IAssinanteReader>();
        assinantes.ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns(chamada =>
            (IReadOnlyList<AssinanteView>)[.. chamada.Arg<IReadOnlyCollection<string>>().Where(contas.Contains)
                .Select(codigo => new AssinanteView(codigo, "Pessoa fictícia", unidade, true, true))]);

        return hostBase.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(assinantes))));
    }
}
