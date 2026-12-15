namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

using System.Diagnostics;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Host.IntegrationTests.Perfis;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Wolverine;
using Wolverine.Runtime;
using Wolverine.Transports;

[Collection(MonolitoComMailpitCollection.Name)]
public sealed class ReentregaComReservaOcupadaNoHostTests(MonolitoComMailpitFixture fixture)
{
    [Fact]
    public async Task EntregarEmail_ReservaOcupada_ReagendaEEntregaAposVencimento()
    {
        await using PausaDosAgentes pausa = await PausarConsumidorOriginalAsync();
        TransporteFalso transporte = new();
        await using WebApplicationFactory<HostAssemblyMarker> host = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ITransporteDeEmail>(transporte))));
        IServiceProvider servicos = host.Services;
        EntregarEmail pedido = await PedidosDeEmailDeTeste.RegistrarAsync(servicos, NovoEmail());
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        try { await ConferirReentregaAsync(db, escopo.ServiceProvider, pedido, transporte); }
        finally { await LimparEnvelopesAsync(db, pedido.Referencia); }
    }

    private async Task<PausaDosAgentes> PausarConsumidorOriginalAsync()
    {
        IListeningAgent agente = fixture.Factory.Services.GetRequiredService<IWolverineRuntime>().Endpoints
            .FindListeningAgent(new Uri("postgresql://email_envio/"))
            ?? throw new InvalidOperationException("O consumidor da fila de e-mail não foi encontrado.");
        return await PausaDosAgentes.PausarAsync([agente]);
    }

    private static async Task ConferirReentregaAsync(UniPlusDbContext db, IServiceProvider servicos, EntregarEmail pedido, TransporteFalso transporte)
    {
        Stopwatch prazo = Stopwatch.StartNew();
        (await ReservarAsync(db, pedido.Referencia)).Should().Be(1);
        await servicos.GetRequiredService<IMessageBus>().PublishAsync(pedido);
        await AguardarAsync(() => ContarAgendadosAsync(db, pedido.Referencia), prazo, "reagendamento");
        transporte.Envios.Should().Be(0);
        (await ContarPendentesReservadosAsync(db, pedido.Referencia)).Should().Be(1);
        await AguardarAsync(() => ContarAceitosAsync(db, pedido.Referencia), prazo, "aceite");
        transporte.Envios.Should().Be(1);
    }

    private static Task<int> ReservarAsync(UniPlusDbContext db, Guid id) => db.Database.ExecuteSqlInterpolatedAsync(
        $"UPDATE plataforma.pedidos_de_email SET reservado_ate = now() + interval '20 seconds', tentativas = 1, situacao = 0, envio_iniciado_em = NULL WHERE id = {id}");

    private static Task<int> ContarAgendadosAsync(UniPlusDbContext db, Guid id)
    {
        string referencia = id.ToString();
        return db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM wolverine.wolverine_incoming_envelopes WHERE status = 'Scheduled' AND message_type ILIKE '%EntregarEmail%' AND position(convert_to({referencia}, 'UTF8') in body) > 0").SingleAsync();
    }

    private static Task<int> ContarPendentesReservadosAsync(UniPlusDbContext db, Guid id) => db.Database.SqlQuery<int>(
        $"SELECT count(*)::int AS \"Value\" FROM plataforma.pedidos_de_email WHERE id = {id} AND situacao = 0 AND tentativas = 1 AND reservado_ate > now() AND envio_iniciado_em IS NULL").SingleAsync();

    private static Task<int> ContarAceitosAsync(UniPlusDbContext db, Guid id) => db.Database.SqlQuery<int>(
        $"SELECT count(*)::int AS \"Value\" FROM plataforma.pedidos_de_email WHERE id = {id} AND situacao = 1 AND conteudo_cifrado IS NULL").SingleAsync();

    private static async Task AguardarAsync(Func<Task<int>> contar, Stopwatch prazo, string etapa)
    {
        while (prazo.Elapsed < TimeSpan.FromSeconds(90))
        {
            if (await contar() == 1) return;
            await Task.Delay(200);
        }
        throw new TimeoutException($"A etapa {etapa} não ocorreu em 90 segundos.");
    }

    private static async Task LimparEnvelopesAsync(UniPlusDbContext db, Guid id)
    {
        string referencia = id.ToString();
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM wolverine.wolverine_incoming_envelopes WHERE status = 'Scheduled' AND message_type ILIKE '%EntregarEmail%' AND position(convert_to({referencia}, 'UTF8') in body) > 0");
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM wolverine_queues.wolverine_queue_email_envio WHERE message_type ILIKE '%EntregarEmail%' AND position(convert_to({referencia}, 'UTF8') in body) > 0");
    }

    private static EnviarEmail NovoEmail() => EnviarEmail.Para(
        Email.Criar("helena@example.org").Value!, "Teste", "Corpo em texto.", "<p>Corpo em HTML.</p>", "instalacao.codigo");

    private sealed class TransporteFalso : ITransporteDeEmail
    {
        private int _envios;
        public int Envios => Volatile.Read(ref _envios);

        public async Task EnviarAsync(EnviarEmail mensagem, Func<Task> aoIniciarEnvio, Func<Task> aoAceitar, CancellationToken cancellationToken)
        {
            await aoIniciarEnvio();
            Interlocked.Increment(ref _envios);
            await aoAceitar();
        }
    }
}
