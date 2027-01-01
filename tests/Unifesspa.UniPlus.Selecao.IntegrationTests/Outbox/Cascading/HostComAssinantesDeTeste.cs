namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O host de teste com o cadastro de assinantes e as unidades fictícios, e as contas que esse cadastro conhece: os
/// testes da análise dos assinantes trocam só esses serviços e conferem os nomes que vêm do cadastro.
/// </summary>
internal static class HostComAssinantesDeTeste
{
    internal const string ContaA = "conta_a";
    internal const string ContaB = "conta_b";
    internal const string PessoaA = "Pessoa fictícia A";
    internal const string PessoaB = "Pessoa fictícia B";

    /// <summary>O cadastro que conhece as duas contas fictícias, na unidade do CEPS.</summary>
    internal static IAssinanteReader CriarCadastro()
    {
        IAssinanteReader assinantes = Substitute.For<IAssinanteReader>();
        assinantes.ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new AssinanteView(ContaA, PessoaA, UnidadesDeTeste.Ceps.OrigemId, true, true),
                new AssinanteView(ContaB, PessoaB, UnidadesDeTeste.Ceps.OrigemId, true, true)]);
        return assinantes;
    }

    internal static IUnidadeReader CriarUnidades()
    {
        Guid unidade = UnidadesDeTeste.Ceps.OrigemId;
        IUnidadeReader unidades = Substitute.For<IUnidadeReader>();
        UnidadeView ceps = new(unidade, "CEPS", "CEPS", "ceps", "Unidade fictícia", null, "ADMINISTRATIVA", false, null);
        unidades.ListarPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(codigos => codigos.Contains("CEPS")), Arg.Any<CancellationToken>()).Returns([ceps]);
        unidades.ObterPorCodigoAsync("CEPS", Arg.Any<CancellationToken>()).Returns(ceps);
        unidades.ObterPorIdAsync(unidade, Arg.Any<CancellationToken>()).Returns(ceps);
        unidades.ObterPorIdSemCacheAsync(unidade, Arg.Any<CancellationToken>()).Returns(ceps);
        return unidades;
    }

    internal static WebApplicationFactory<HostAssemblyMarker> CriarHost(CascadingFixture fixture, TimeProvider? relogio = null) =>
        MontarHost(fixture, CriarCadastro(), relogio);

    internal static WebApplicationFactory<HostAssemblyMarker> CriarHost(CascadingFixture fixture, IAssinanteReader assinantes, TimeProvider? relogio = null) =>
        MontarHost(fixture, assinantes, relogio);

    private static WebApplicationFactory<HostAssemblyMarker> MontarHost(CascadingFixture fixture, IAssinanteReader assinantes, TimeProvider? relogio) =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(assinantes));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(CriarUnidades()));
            if (relogio is not null) servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(relogio));
        }));
}
