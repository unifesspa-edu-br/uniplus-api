namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Wolverine;

[Collection(MonolitoComMailpitCollection.Name)]
public sealed class ReentregaComReservaOcupadaNoHostTests(MonolitoComMailpitFixture fixture)
{
    private readonly string _assunto = "Reentrega " + Guid.NewGuid().ToString("N");

    [Fact]
    public async Task EntregarEmail_ReservaOcupada_ReagendaEEntregaAposVencimento()
    {
        IServiceProvider servicos = fixture.Factory.Services;
        EntregarEmail pedido = await PedidosDeEmailDeTeste.RegistrarAsync(servicos, NovoEmail());
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        try { await ConferirReentregaAsync(db, escopo.ServiceProvider, pedido); }
        finally { await LimparEnvelopesAsync(db, pedido.Referencia); }
    }

    private async Task ConferirReentregaAsync(UniPlusDbContext db, IServiceProvider servicos, EntregarEmail pedido)
    {
        Stopwatch prazo = Stopwatch.StartNew();
        (await ReservarAsync(db, pedido.Referencia)).Should().Be(1);
        await servicos.GetRequiredService<IMessageBus>().PublishAsync(pedido);
        await AguardarAsync(() => ContarAgendadosAsync(db, pedido.Referencia), prazo, "reagendamento");
        (await ContarMensagensAsync()).Should().Be(0, "nada pode sair enquanto a reserva está ocupada");
        (await ContarPendentesReservadosAsync(db, pedido.Referencia)).Should().Be(1);
        await AguardarAsync(() => ContarAceitosAsync(db, pedido.Referencia), prazo, "aceite");
        (await ContarMensagensAsync()).Should().Be(1, "o e-mail deve sair uma única vez depois do vencimento da reserva");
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

    private async Task<int> ContarMensagensAsync()
    {
        using HttpClient mailpit = new() { BaseAddress = fixture.ApiDoMailpit };
        JsonElement lista = await mailpit.GetFromJsonAsync<JsonElement>("/api/v1/messages");
        return lista.GetProperty("messages").EnumerateArray()
            .Count(m => string.Equals(m.GetProperty("Subject").GetString(), _assunto, StringComparison.Ordinal));
    }

    private static async Task AguardarAsync(Func<Task<int>> contar, Stopwatch prazo, string etapa)
    {
        while (prazo.Elapsed < TimeSpan.FromSeconds(90))
        {
            if (await contar() == 1) return;
            await Task.Delay(200);
        }

        throw new TimeoutException($"A etapa {etapa} não ocorreu em 90 segundos.");
    }

    private static Task<int> LimparEnvelopesAsync(UniPlusDbContext db, Guid id)
    {
        string referencia = id.ToString();
        return db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM wolverine.wolverine_incoming_envelopes WHERE message_type ILIKE '%EntregarEmail%' AND position(convert_to({referencia}, 'UTF8') in body) > 0");
    }

    private EnviarEmail NovoEmail() => EnviarEmail.Para(
        Email.Criar("helena@example.org").Value!, _assunto, "Corpo em texto.", "<p>Corpo em HTML.</p>", "instalacao.codigo");
}
