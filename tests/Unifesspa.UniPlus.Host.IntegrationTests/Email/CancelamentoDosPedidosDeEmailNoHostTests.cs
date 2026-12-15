namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

[Collection(MonolitoComMailpitCollection.Name)]
public sealed class CancelamentoDosPedidosDeEmailNoHostTests(MonolitoComMailpitFixture fixture)
{
    private IServiceProvider Servicos => fixture.Factory.Services;

    [Fact(DisplayName = "Pedido pendente sem envio iniciado é cancelado e perde o conteúdo cifrado")]
    public async Task Cancelar_PedidoPendenteSemEnvioIniciado_CancelaELimpaOConteudo()
    {
        EntregarEmail pedido = await PedidosDeEmailDeTeste.RegistrarAsync(Servicos, NovoEmail());

        int cancelados = await CancelarAsync(pedido.Referencia);

        cancelados.Should().Be(1);
        (await LerAsync(pedido.Referencia)).Should().Be((SituacaoDoPedidoDeEmail.Cancelado, false));
    }

    [Fact(DisplayName = "Pedido com envio já iniciado não é alterado pelo cancelamento")]
    public async Task Cancelar_PedidoComEnvioIniciado_PreservaODesfecho()
    {
        EntregarEmail pedido = await PedidosDeEmailDeTeste.RegistrarAsync(Servicos, NovoEmail());
        await IniciarEnvioAsync(pedido.Referencia);

        int cancelados = await CancelarAsync(pedido.Referencia);

        cancelados.Should().Be(0);
        (await LerAsync(pedido.Referencia)).Should().Be((SituacaoDoPedidoDeEmail.Pendente, true));
    }

    [Fact(DisplayName = "Cancelamento desfeito junto com a transação do chamador mantém o pedido pendente")]
    public async Task Cancelar_TransacaoDesfeita_MantemOPedidoPendente()
    {
        EntregarEmail pedido = await PedidosDeEmailDeTeste.RegistrarAsync(Servicos, NovoEmail());

        await CancelarAsync(pedido.Referencia, confirmar: false);

        (await LerAsync(pedido.Referencia)).Should().Be((SituacaoDoPedidoDeEmail.Pendente, true));
    }

    private async Task<int> CancelarAsync(Guid referencia, bool confirmar = true)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync();
        int cancelados = await escopo.ServiceProvider.GetRequiredService<IRegistroDePedidosDeEmail>()
            .CancelarNaoIniciadosAsync([referencia], CancellationToken.None);
        if (confirmar)
        {
            await transacao.CommitAsync();
        }

        return cancelados;
    }

    private async Task IniciarEnvioAsync(Guid referencia)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await contexto.Database.ExecuteSqlAsync($"UPDATE plataforma.pedidos_de_email SET envio_iniciado_em = now() WHERE id = {referencia}");
    }

    private async Task<(SituacaoDoPedidoDeEmail Situacao, bool TemConteudo)> LerAsync(Guid referencia)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        PedidoLido lido = await contexto.Set<PedidoDeEmail>().AsNoTracking().Where(p => p.Id == referencia)
            .Select(p => new PedidoLido(p.Situacao, p.ConteudoCifrado != null)).SingleAsync();
        return (lido.Situacao, lido.TemConteudo);
    }

    private static EnviarEmail NovoEmail() =>
        new(Guid.NewGuid(), "helena@example.org", "Cancelamento", "Texto", "<p>Texto</p>", "instalacao.codigo");
}

internal sealed record PedidoLido(SituacaoDoPedidoDeEmail Situacao, bool TemConteudo);
