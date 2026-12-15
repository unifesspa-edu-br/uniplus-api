namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Wolverine.EntityFrameworkCore;

[Collection(MonolitoComMailpitCollection.Name)]
public sealed class PedidoDeEmailSemDadoPessoalNoHostTests(MonolitoComMailpitFixture fixture)
{
    private readonly string _endereco = $"helena.{Guid.NewGuid():N}"[..15] + "@example.org";
    private const string Assunto = "Confirmação de Helena Bianca Sueli Rezende";
    private readonly string _codigo = System.Security.Cryptography.RandomNumberGenerator.GetInt32(10_000_000, 100_000_000).ToString(System.Globalization.CultureInfo.InvariantCulture);
    private string Texto => $"Código de confirmação de teste: {_codigo}";

    [Fact]
    public async Task Registrar_ConteudoCifrado_PreservaVinculoEConteudo()
    {
        EntregarEmail referencia = await PedidosDeEmailDeTeste.RegistrarAsync(fixture.Factory.Services, NovoEmail());
        EnviarEmail lido = await PedidosDeEmailDeTeste.LerAsync(fixture.Factory.Services, referencia);
        string.Equals(lido.Destinatario, _endereco, StringComparison.Ordinal).Should().BeTrue("o destinatário deve ser preservado");
        lido.Finalidade.Should().Be("instalacao.codigo");
        string.Equals(lido.Assunto, Assunto, StringComparison.Ordinal).Should().BeTrue("o assunto deve ser preservado");
        string.Equals(lido.CorpoTexto, Texto, StringComparison.Ordinal).Should().BeTrue("o texto deve ser preservado");
    }

    [Fact]
    public async Task Registrar_ConteudoGravado_NaoExibeDadosEmClaro()
    {
        EnviarEmail email = NovoEmail();
        await PedidosDeEmailDeTeste.RegistrarAsync(fixture.Factory.Services, email);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (await ContarPedidosAsync(db, email.MensagemId)).Should().Be(1, "o pedido deve existir");
        foreach (string valor in new[] { _endereco, Assunto, Texto, _codigo })
            (await ContarConteudoEmClaroAsync(db, email.MensagemId, valor)).Should().Be(0, "o conteúdo deve estar cifrado");
    }

    private static Task<int> ContarConteudoEmClaroAsync(UniPlusDbContext db, Guid id, string valor) => db.Database
        .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM plataforma.pedidos_de_email WHERE id = {id} AND position(convert_to({valor}, 'UTF8') in conteudo_cifrado) > 0").SingleAsync();

    [Fact]
    public async Task RegistrarEReservarEnvelope_Rollback_DesfazPedidoEEnvelope()
    {
        EnviarEmail email = NovoEmail();
        await RegistrarEDesfazerAsync(email);
        await using AsyncServiceScope consulta = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = consulta.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (await ContarPedidosAsync(contexto, email.MensagemId)).Should().Be(0);
        (await ContarEnvelopesAsync(contexto, email.MensagemId)).Should().Be(0);
    }

    private async Task RegistrarEDesfazerAsync(EnviarEmail email)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await db.Database.BeginTransactionAsync();
        EntregarEmail referencia = (await escopo.ServiceProvider.GetRequiredService<IRegistroDePedidosDeEmail>()
            .RegistrarAsync([email], CancellationToken.None)).Single();
        await escopo.ServiceProvider.GetRequiredService<IDbContextOutbox<UniPlusDbContext>>().PublishAsync(referencia);
        (await ContarPedidosAsync(db, email.MensagemId)).Should().Be(1);
        (await ContarEnvelopesAsync(db, email.MensagemId)).Should().Be(1);
        await ConferirEnvelopeDeSaidaAsync(db, email.MensagemId);
        await transacao.RollbackAsync();
    }

    private async Task ConferirEnvelopeDeSaidaAsync(UniPlusDbContext db, Guid id)
    {
        foreach (string valor in new[] { _endereco, Assunto, Texto, _codigo })
            (await ContarValorNoEnvelopeAsync(db, id, valor)).Should().Be(0, "o envelope não deve conter o conteúdo");
    }

    private static Task<int> ContarValorNoEnvelopeAsync(UniPlusDbContext db, Guid id, string valor) => db.Database
        .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM wolverine.wolverine_outgoing_envelopes WHERE message_type ILIKE '%EntregarEmail%' AND position(convert_to({id.ToString()}, 'UTF8') in body) > 0 AND position(convert_to({valor}, 'UTF8') in body) > 0").SingleAsync();

    private static Task<int> ContarPedidosAsync(UniPlusDbContext db, Guid id) => db.Database
        .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM plataforma.pedidos_de_email WHERE id = {id}").SingleAsync();

    private static Task<int> ContarEnvelopesAsync(UniPlusDbContext db, Guid id) => db.Database
        .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM wolverine.wolverine_outgoing_envelopes WHERE message_type ILIKE '%EntregarEmail%' AND position(convert_to({id.ToString()}, 'UTF8') in body) > 0").SingleAsync();

    private EnviarEmail NovoEmail() => EnviarEmail.Para(
        Email.Criar(_endereco).Value!, Assunto, Texto, $"<p>{Texto}</p>", "instalacao.codigo");
}
