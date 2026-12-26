namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Wolverine.EntityFrameworkCore;

/// <summary>O e-mail de prazo curto não espera atrás dos avisos em volume.</summary>
[Collection(MonolitoComMailpitCollection.Name)]
public sealed class PrazoCurtoDosEmailsNoHostTests(MonolitoComMailpitFixture fixture)
{
    private const string Aviso = "selecao.sessao-agendada";
    private const string CodigoComPrazoCurto = "selecao.codigo-de-confirmacao-do-email";
    private const int Avisos = 1000;
    private const int EnviosDosAvisos = 3;

    // Três falhas esgotam as novas tentativas imediatas: a quarta é reagendada, e também não pode esperar os avisos.
    private const int FalhasDoCodigo = 3;

    [Fact(DisplayName = "Com mil avisos na fila e o relay lento para eles, o código que falha é tentado de novo e entregue")]
    public async Task Codigo_NaoEsperaAtrasDosAvisos()
    {
        RetencaoNoRelay retencao = ReterOsAvisos();
        List<Guid> avisos = [];
        string assuntoDosAvisos = $"Aviso {Guid.NewGuid():N}";
        try
        {
            avisos.AddRange(await PublicarAsync(Aviso, assuntoDosAvisos, Avisos));
            await AguardarOsEnviosOcupadosAsync(retencao);
            await EntregarOCodigoAposFalhasAsync(retencao, assuntoDosAvisos);
        }
        finally
        {
            await LiberarORelayAsync(avisos, retencao);
        }
    }

    private RetencaoNoRelay ReterOsAvisos()
    {
        RetencaoNoRelay retencao = new(Aviso);
        fixture.Factory.Retencao = retencao;

        return retencao;
    }

    private static Task AguardarOsEnviosOcupadosAsync(RetencaoNoRelay retencao) =>
        AguardarAsync(() => Task.FromResult(retencao.Retidas >= EnviosDosAvisos), "os envios dos avisos não ficaram ocupados");

    private async Task EntregarOCodigoAposFalhasAsync(RetencaoNoRelay retencao, string assuntoDosAvisos)
    {
        string assunto = $"Código {Guid.NewGuid():N}";
        fixture.Factory.FalhasPendentes = FalhasDoCodigo;
        await PublicarAsync(CodigoComPrazoCurto, assunto, 1);

        using HttpClient mailpit = new() { BaseAddress = fixture.ApiDoMailpit };
        await AguardarAsync(
            async () => (await PedidosDeEmailDeTeste.BuscarPorAssuntoAsync(mailpit, assunto)).Count == 1, "o código não chegou");
        (await PedidosDeEmailDeTeste.BuscarPorAssuntoAsync(mailpit, assuntoDosAvisos)).Should().BeEmpty();
        retencao.Retidas.Should().BeGreaterThanOrEqualTo(EnviosDosAvisos);
    }

    // Os avisos que ainda não saíram são cancelados, para não ocupar o relay nos testes seguintes.
    private async Task LiberarORelayAsync(IReadOnlyList<Guid> avisos, RetencaoNoRelay retencao)
    {
        await CancelarAsync(avisos);
        fixture.Factory.FalhasPendentes = 0;
        retencao.Liberar();
        fixture.Factory.Retencao = null;
    }

    [Fact(DisplayName = "A transação desfeita não deixa código na fila dos e-mails de prazo curto")]
    public async Task Codigo_ComATransacaoDesfeita_NaoFicaNaFila()
    {
        IReadOnlyList<Guid> pedidos = await PublicarAsync(CodigoComPrazoCurto, $"Código {Guid.NewGuid():N}", 1, confirmar: false);

        (await ContarNaFilaDoCodigoAsync(pedidos[0])).Should().Be(0);
    }

    private async Task<long> ContarNaFilaDoCodigoAsync(Guid pedido)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        string texto = pedido.ToString();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Database
            .SqlQuery<long>(
                $"""SELECT count(*) AS "Value" FROM wolverine_queues.wolverine_queue_email_codigo WHERE position(convert_to({texto}, 'UTF8') in body) > 0""")
            .SingleAsync();
    }

    private async Task<IReadOnlyList<Guid>> PublicarAsync(string finalidade, string assunto, int quantidade, bool confirmar = true)
    {
        List<EnviarEmail> mensagens = [.. Enumerable.Range(0, quantidade).Select(_ => EnviarEmail.Para(
            Email.Criar("helena@example.org").Value!, assunto, "Texto.", "<p>Texto.</p>", finalidade))];
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync();
        IReadOnlyList<object> convertidas = await escopo.ServiceProvider.GetRequiredService<IRegistroDePedidosDeEmail>()
            .ConverterAsync(mensagens, CancellationToken.None);
        await GravarNaSaidaAsync(
            escopo.ServiceProvider.GetRequiredService<IDbContextOutbox<UniPlusDbContext>>(), convertidas, transacao, confirmar);

        return [.. mensagens.Select(static mensagem => mensagem.MensagemId)];
    }

    private static async Task GravarNaSaidaAsync(
        IDbContextOutbox<UniPlusDbContext> saida, IReadOnlyList<object> mensagens, IDbContextTransaction transacao, bool confirmar)
    {
        foreach (object mensagem in mensagens)
        {
            await saida.PublishAsync(mensagem);
        }

        if (!confirmar)
        {
            await transacao.RollbackAsync();
            return;
        }

        await transacao.CommitAsync();
        await saida.FlushOutgoingMessagesAsync();
    }

    private async Task CancelarAsync(IReadOnlyList<Guid> pedidos)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync();
        await escopo.ServiceProvider.GetRequiredService<IRegistroDePedidosDeEmail>().CancelarNaoIniciadosAsync(pedidos, CancellationToken.None);
        await transacao.CommitAsync();
    }

    private static async Task AguardarAsync(Func<Task<bool>> condicao, string falha)
    {
        DateTime fim = DateTime.UtcNow + TimeSpan.FromSeconds(90);
        while (!await condicao())
        {
            DateTime.UtcNow.Should().BeBefore(fim, falha);
            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }
    }
}
