namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

[CollectionDefinition(Nome, DisableParallelization = true)]
public sealed class AvisoDaSessaoNoPostgres : ICollectionFixture<AvisoDaSessaoFixture>
{
    internal const string Nome = "Aviso da sessão com transporte interno";
}

/// <summary>Um único host consome as filas deste banco e todo e-mail termina no transporte em memória.</summary>
public sealed class AvisoDaSessaoFixture : MonolitoPostgresFixtureBase<CascadingApiFactory>
{
    internal ConfirmacaoDoAvisoDaSessao Confirmacao { get; } = new();
    internal TransporteDoAvisoEmMemoria Transporte { get; } = new();

    protected override CascadingApiFactory CreateFactory(string connectionString) => new(connectionString, ConfigurarServicos);

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await UnidadesDeTesteNoCadastro.SemearAsync(Factory.Services);
    }

    private void ConfigurarServicos(IServiceCollection servicos)
    {
        servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(Confirmacao));
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ITransporteDeEmail>(Transporte));
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IChamadasPublicadasReader>(
            new EnvioTerminadoAnteontem(() => AssuncaoPelaRotaDeTeste.CriarContexto(this))));
        servicos.PostConfigure<AvisoDaSessaoOptions>(opcoes =>
            opcoes.EnderecoDosAgendamentos = "https://portal.example.org/meus-agendamentos");
    }
}
