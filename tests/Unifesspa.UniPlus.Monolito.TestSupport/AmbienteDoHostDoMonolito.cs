namespace Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

public sealed class AmbienteDoHostDoMonolito : IAsyncDisposable
{
    private const ushort PortaRabbit = 5672;
    // O RabbitMQ é obrigatório na API e não convive com o stub dos transportes externos,
    // que também apagaria as filas do Postgres.
    private readonly IContainer _rabbit = new ContainerBuilder("rabbitmq:4.1.4-management-alpine")
        .WithPortBinding(PortaRabbit, true)
        .WithEnvironment("RABBITMQ_DEFAULT_USER", "uniplus_test")
        .WithEnvironment("RABBITMQ_DEFAULT_PASS", "uniplus_test")
        .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Server startup complete"))
        .Build();
    private readonly Dictionary<string, string?> _anteriores = [];

    public Task IniciarAsync() => _rabbit.StartAsync();

    public void Configurar(string connectionString)
    {
        DefinirVariavel("ConnectionStrings__UniPlusDb", connectionString);
        // O espaço desativa o Kafka sem apagar a variável em runtimes que removem valores vazios.
        DefinirVariavel("Kafka__BootstrapServers", " ");
        DefinirVariavel("RabbitMq__Uri", $"amqp://uniplus_test:uniplus_test@{_rabbit.Hostname}:{_rabbit.GetMappedPublicPort(PortaRabbit)}");
    }

    public async ValueTask DisposeAsync()
    {
        foreach ((string nome, string? valor) in _anteriores)
            Environment.SetEnvironmentVariable(nome, valor);
        await _rabbit.DisposeAsync().ConfigureAwait(false);
    }

    private void DefinirVariavel(string nome, string valor)
    {
        _anteriores[nome] = Environment.GetEnvironmentVariable(nome);
        Environment.SetEnvironmentVariable(nome, valor);
    }
}
