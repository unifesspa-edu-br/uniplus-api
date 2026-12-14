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
    private const string Endereco = "helena@example.org";
    private const string Assunto = "Confirmação de Helena Bianca Sueli Rezende";
    private const string Texto = "Código de confirmação de teste: 481516";

    [Fact]
    public async Task Registrar_ConteudoCifrado_PreservaVinculoEConteudo()
    {
        EntregarEmail referencia = await PedidosDeEmailDeTeste.RegistrarAsync(fixture.Factory.Services, NovoEmail());
        EnviarEmail lido = await PedidosDeEmailDeTeste.LerAsync(fixture.Factory.Services, referencia);
        lido.Destinatario.Should().Be(Endereco);
        lido.Finalidade.Should().Be("instalacao.codigo");
        lido.Assunto.Should().Be(Assunto);
        lido.CorpoTexto.Should().Be(Texto);
    }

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
        await transacao.RollbackAsync();
    }

    private static Task<int> ContarPedidosAsync(UniPlusDbContext db, Guid id) => db.Database
        .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM plataforma.pedidos_de_email WHERE id = {id}").SingleAsync();

    private static Task<int> ContarEnvelopesAsync(UniPlusDbContext db, Guid id) => db.Database
        .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM wolverine.wolverine_outgoing_envelopes WHERE position(convert_to({id.ToString()}, 'UTF8') in body) > 0").SingleAsync();

    private static EnviarEmail NovoEmail() => EnviarEmail.Para(
        Email.Criar(Endereco).Value!, Assunto, Texto, $"<p>{Texto}</p>", "instalacao.codigo");
}
