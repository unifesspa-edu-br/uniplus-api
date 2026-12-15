namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

using System.Globalization;
using System.Security.Cryptography;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Host.IntegrationTests.Perfis;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.Runtime;
using Wolverine.Transports;

[Collection(MonolitoComMailpitCollection.Name)]
public sealed class ConteudoDoPedidoNaSaidaEmFilaNoHostTests(MonolitoComMailpitFixture fixture)
{
    private const string Assunto = "Confirmação de Helena Bianca Sueli Rezende";
    private const string Frase = "Sua confirmação está pronta para utilização";
    private readonly string _endereco = $"helena.{Guid.NewGuid():N}"[..15] + "@example.org";
    private readonly string _codigo = RandomNumberGenerator.GetInt32(10_000_000, 100_000_000).ToString(CultureInfo.InvariantCulture);
    private IServiceProvider Servicos => fixture.Factory.Services;
    private string[] Valores => [_endereco, Assunto, Frase, _codigo];

    [Fact]
    public async Task PublicarNaTransacao_GravaSaidaEPedidoSemConteudoEmClaro()
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await db.Database.BeginTransactionAsync();
        EntregarEmail referencia = await RegistrarAsync(escopo.ServiceProvider);
        await escopo.ServiceProvider.GetRequiredService<IDbContextOutbox<UniPlusDbContext>>().PublishAsync(referencia);
        await ConferirAsync(db, Tabela.Saida, referencia.Referencia);
        await ConferirAsync(db, Tabela.Pedido, referencia.Referencia);
        await transacao.RollbackAsync();
    }

    [Fact]
    public async Task PublicarAgendado_GravaFilaAgendadaSemConteudoEmClaro()
    {
        EntregarEmail referencia = await PedidosDeEmailDeTeste.RegistrarAsync(Servicos, NovoEmail());
        await PublicarEConferirFilaAsync(referencia, Tabela.Agendada, new DeliveryOptions { ScheduleDelay = TimeSpan.FromHours(1) });
    }

    [Fact]
    public async Task PublicarComConsumidorPausado_GravaFilaSemConteudoEmClaro()
    {
        IListeningAgent agente = Servicos.GetRequiredService<IWolverineRuntime>().Endpoints
            .FindListeningAgent(new Uri("postgresql://email_envio/"))
            ?? throw new InvalidOperationException("O consumidor da fila de e-mail não foi encontrado.");
        await using PausaDosAgentes pausa = await PausaDosAgentes.PausarAsync([agente]);
        EntregarEmail referencia = await PedidosDeEmailDeTeste.RegistrarAsync(Servicos, NovoEmail());
        await PublicarEConferirFilaAsync(referencia, Tabela.Fila, new DeliveryOptions());
    }

    private async Task PublicarEConferirFilaAsync(EntregarEmail referencia, Tabela tabela, DeliveryOptions opcoes)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        try
        {
            await escopo.ServiceProvider.GetRequiredService<IMessageBus>().PublishAsync(referencia, opcoes);
            await AguardarLinhaAsync(db, tabela, referencia.Referencia);
            await ConferirAsync(db, tabela, referencia.Referencia);
        }
        finally
        {
            await LimparFilaAsync(db, tabela, referencia.Referencia);
        }
    }

    private static async Task AguardarLinhaAsync(UniPlusDbContext db, Tabela tabela, Guid id)
    {
        DateTime limite = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < limite && await ContarAsync(db, tabela, id, "") == 0)
        {
            await Task.Delay(100);
        }
    }

    private async Task ConferirAsync(UniPlusDbContext db, Tabela tabela, Guid id)
    {
        (await ContarAsync(db, tabela, id, "")).Should().Be(1, "a linha da referência deve existir");
        foreach (string valor in Valores)
        {
            (await ContarAsync(db, tabela, id, valor)).Should().Be(0, "o conteúdo não deve aparecer em claro");
        }
    }

    private static Task<int> ContarAsync(UniPlusDbContext db, Tabela tabela, Guid id, string valor)
    {
        string referencia = id.ToString();
        FormattableString sql = tabela switch
        {
            Tabela.Saida => $"SELECT count(*)::int AS \"Value\" FROM wolverine.wolverine_outgoing_envelopes WHERE message_type ILIKE '%EntregarEmail%' AND position(convert_to({referencia}, 'UTF8') in body) > 0 AND ({valor} = '' OR position(convert_to({valor}, 'UTF8') in body) > 0)",
            Tabela.Fila => $"SELECT count(*)::int AS \"Value\" FROM wolverine_queues.wolverine_queue_email_envio WHERE message_type ILIKE '%EntregarEmail%' AND position(convert_to({referencia}, 'UTF8') in body) > 0 AND ({valor} = '' OR position(convert_to({valor}, 'UTF8') in body) > 0)",
            Tabela.Agendada => $"SELECT count(*)::int AS \"Value\" FROM wolverine_queues.wolverine_queue_email_envio_scheduled WHERE message_type ILIKE '%EntregarEmail%' AND position(convert_to({referencia}, 'UTF8') in body) > 0 AND ({valor} = '' OR position(convert_to({valor}, 'UTF8') in body) > 0)",
            Tabela.Pedido => $"SELECT count(*)::int AS \"Value\" FROM plataforma.pedidos_de_email WHERE id = {id} AND conteudo_cifrado IS NOT NULL AND ({valor} = '' OR position(convert_to({valor}, 'UTF8') in conteudo_cifrado) > 0)",
            _ => throw new ArgumentOutOfRangeException(nameof(tabela)),
        };
        return db.Database.SqlQuery<int>(sql).SingleAsync();
    }

    private static Task<int> LimparFilaAsync(UniPlusDbContext db, Tabela tabela, Guid id)
    {
        string referencia = id.ToString();
        FormattableString sql = tabela switch
        {
            Tabela.Fila => $"DELETE FROM wolverine_queues.wolverine_queue_email_envio WHERE message_type ILIKE '%EntregarEmail%' AND position(convert_to({referencia}, 'UTF8') in body) > 0",
            Tabela.Agendada => $"DELETE FROM wolverine_queues.wolverine_queue_email_envio_scheduled WHERE message_type ILIKE '%EntregarEmail%' AND position(convert_to({referencia}, 'UTF8') in body) > 0",
            _ => throw new ArgumentOutOfRangeException(nameof(tabela)),
        };
        return db.Database.ExecuteSqlInterpolatedAsync(sql);
    }

    private async Task<EntregarEmail> RegistrarAsync(IServiceProvider servicos) =>
        (await servicos.GetRequiredService<IRegistroDePedidosDeEmail>().RegistrarAsync([NovoEmail()], CancellationToken.None)).Single();

    private EnviarEmail NovoEmail() => EnviarEmail.Para(
        Email.Criar(_endereco).Value!, Assunto, $"{Frase}: {_codigo}", $"<p>{Frase}: {_codigo}</p>", "instalacao.codigo");

    private enum Tabela { Saida, Fila, Agendada, Pedido }
}
