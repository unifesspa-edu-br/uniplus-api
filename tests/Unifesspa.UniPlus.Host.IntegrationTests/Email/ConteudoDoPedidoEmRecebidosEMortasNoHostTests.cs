namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

using System.Globalization;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

using AwesomeAssertions;

using MailKit.Net.Smtp;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Wolverine;

[Collection(MonolitoComMailpitCollection.Name)]
public sealed class ConteudoDoPedidoEmRecebidosEMortasNoHostTests(MonolitoComMailpitFixture fixture)
{
    private readonly string _endereco = $"helena.{Guid.NewGuid():N}"[..15] + "@example.org";
    private readonly string _assunto = $"Confirmação {Guid.NewGuid():N}";
    private readonly string _frase = $"Confirmação de teste {Guid.NewGuid():N}";
    private readonly string _codigo = RandomNumberGenerator.GetInt32(10_000_000, 100_000_000).ToString(CultureInfo.InvariantCulture);
    private string[] Valores => [_endereco, _assunto, _frase, _codigo];

    [Fact]
    public async Task Entregar_ComSucesso_RecebidoNaoContemDadosEPedidoFicaAceito()
    {
        EntregarEmail referencia = await PublicarAsync();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await AguardarAsync(() => ContarAceitoSemConteudoAsync(db, referencia.Referencia));
        await ConferirRecebidoAsync(db, referencia.Referencia);
        (await ContarAceitoSemConteudoAsync(db, referencia.Referencia)).Should().Be(1);
    }

    [Fact]
    public async Task Entregar_ComFalhaPermanente_MensagemMortaNaoContemDadosEPedidoFicaFalho()
    {
        fixture.Factory.ConfigurarFalha(new SmtpCommandException(SmtpErrorCode.RecipientNotAccepted,
            SmtpStatusCode.MailboxUnavailable, $"{_endereco} {_frase}"), depoisDoInicio: true);
        try { await ConferirFalhaPermanenteAsync(); }
        finally { fixture.Factory.LimparFalhaConfigurada(); }
    }

    [Fact]
    public async Task Entregar_AposFalhaTransitoria_EnviaUmaVezESemDadosNasTabelas()
    {
        fixture.Factory.ConfigurarFalha(new IOException("Relay indisponível."), depoisDoInicio: false);
        try { await ConferirFalhaTransitoriaAsync(); }
        finally { fixture.Factory.LimparFalhaConfigurada(); }
    }

    private async Task ConferirFalhaPermanenteAsync()
    {
        EntregarEmail referencia = await PublicarAsync();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await AguardarAsync(() => ContarMortasAsync(db, referencia.Referencia, ""));
        (await ContarFalhosAsync(db, referencia.Referencia)).Should().Be(1, "o pedido deve ficar falho");
        await ConferirMortasAsync(db, referencia.Referencia);
    }

    private async Task ConferirFalhaTransitoriaAsync()
    {
        EntregarEmail referencia = await PublicarAsync();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await AguardarAsync(() => ContarAceitoSemConteudoAsync(db, referencia.Referencia));
        await ConferirRecebidoAsync(db, referencia.Referencia);
        (await ContarMortasAsync(db, referencia.Referencia, "")).Should().Be(0, "não deve haver mensagem morta");
        foreach (string valor in Valores)
            (await ContarValorEmMortasAsync(db, valor)).Should().Be(0, "o conteúdo não deve aparecer em mensagens mortas");
        (await ContarMensagensAsync()).Should().Be(1, "a mensagem deve ser aceita uma vez pelo servidor de teste");
    }

    private async Task<EntregarEmail> PublicarAsync()
    {
        EnviarEmail email = EnviarEmail.Para(Email.Criar(_endereco).Value!, _assunto,
            $"{_frase}: {_codigo}", $"<p>{_frase}: {_codigo}</p>", "instalacao.codigo");
        EntregarEmail referencia = await PedidosDeEmailDeTeste.RegistrarAsync(fixture.Factory.Services, email);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>().PublishAsync(referencia);
        return referencia;
    }

    private static async Task AguardarAsync(Func<Task<int>> contar)
    {
        DateTime limite = DateTime.UtcNow.AddSeconds(60);
        while (DateTime.UtcNow < limite && await contar() == 0)
            await Task.Delay(200);
        (await contar()).Should().Be(1, "o processamento deve terminar");
    }

    private async Task ConferirRecebidoAsync(UniPlusDbContext db, Guid id)
    {
        await AguardarAsync(() => ContarRecebidosAsync(db, id, ""));
        foreach (string valor in Valores)
            (await ContarRecebidosAsync(db, id, valor)).Should().Be(0, "o conteúdo não deve aparecer no recebido");
    }

    private async Task ConferirMortasAsync(UniPlusDbContext db, Guid id)
    {
        (await ContarMortasAsync(db, id, "")).Should().Be(1, "a mensagem morta deve existir");
        foreach (string valor in Valores)
            (await ContarMortasAsync(db, id, valor)).Should().Be(0, "o conteúdo não deve aparecer na mensagem morta");
    }

    private static Task<int> ContarAceitoSemConteudoAsync(UniPlusDbContext db, Guid id) => db.Database
        .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM plataforma.pedidos_de_email WHERE id = {id} AND situacao = 1 AND conteudo_cifrado IS NULL").SingleAsync();

    private static Task<int> ContarFalhosAsync(UniPlusDbContext db, Guid id) => db.Database
        .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM plataforma.pedidos_de_email WHERE id = {id} AND situacao = 2").SingleAsync();

    private static Task<int> ContarRecebidosAsync(UniPlusDbContext db, Guid id, string valor) => db.Database
        .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM wolverine.wolverine_incoming_envelopes WHERE message_type ILIKE '%EntregarEmail%' AND status = 'Handled' AND position(convert_to({id.ToString()}, 'UTF8') in body) > 0 AND ({valor} = '' OR position(convert_to({valor}, 'UTF8') in body) > 0)").SingleAsync();

    private static Task<int> ContarMortasAsync(UniPlusDbContext db, Guid id, string valor) => db.Database
        .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM wolverine.wolverine_dead_letters WHERE message_type ILIKE '%EntregarEmail%' AND position(convert_to({id.ToString()}, 'UTF8') in body) > 0 AND ({valor} = '' OR position(convert_to({valor}, 'UTF8') in body) > 0 OR position({valor} in coalesce(exception_message, '')) > 0 OR position({valor} in coalesce(exception_type, '')) > 0)").SingleAsync();

    private static Task<int> ContarValorEmMortasAsync(UniPlusDbContext db, string valor) => db.Database
        .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM wolverine.wolverine_dead_letters WHERE position(convert_to({valor}, 'UTF8') in body) > 0 OR position({valor} in coalesce(exception_message, '')) > 0 OR position({valor} in coalesce(exception_type, '')) > 0").SingleAsync();

    private async Task<int> ContarMensagensAsync()
    {
        using HttpClient mailpit = new() { BaseAddress = fixture.ApiDoMailpit };
        JsonElement lista = await mailpit.GetFromJsonAsync<JsonElement>("/api/v1/messages");
        return lista.GetProperty("messages").EnumerateArray()
            .Count(m => string.Equals(m.GetProperty("Subject").GetString(), _assunto, StringComparison.Ordinal));
    }
}
