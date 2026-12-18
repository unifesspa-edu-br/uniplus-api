namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

using System.Collections.Concurrent;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;

public sealed class MonolitoComFalhaNaConversaoFixture : MonolitoPostgresFixtureBase<MonolitoComFalhaNaConversaoApiFactory>
{
    protected override MonolitoComFalhaNaConversaoApiFactory CreateFactory(string connectionString) => new(connectionString);
}

public sealed class MonolitoComFalhaNaConversaoApiFactory(string connectionString) : MonolitoApiFactory(connectionString, wolverineEnabled: true)
{
    internal FalhaNoCommitDaConversao Falha { get; } = new();
    internal TransporteDeEmailDeTeste Transporte { get; } = new();

    protected override IEnumerable<KeyValuePair<string, string?>> OverridesAdicionais() =>
    [
        new("Email:Smtp:Host", "localhost"),
        new("Email:Smtp:Porta", "25"),
        new("Email:Smtp:Seguranca", "Nenhuma"),
        new("Email:Smtp:Remetente", "nao-responda@uniplus.local"),
    ];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(Falha));
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ITransporteDeEmail>(Transporte));
        });
    }
}

internal sealed class TransporteDeEmailDeTeste : ITransporteDeEmail
{
    internal ConcurrentQueue<Guid> Enviados { get; } = new();

    public async Task EnviarAsync(EnviarEmail mensagem, Func<Task> aoIniciarEnvio, Func<Task> aoAceitar, CancellationToken cancellationToken)
    {
        await aoIniciarEnvio();
        Enviados.Enqueue(mensagem.MensagemId);
        await aoAceitar();
    }
}
