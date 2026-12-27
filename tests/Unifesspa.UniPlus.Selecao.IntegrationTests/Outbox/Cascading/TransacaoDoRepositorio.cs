namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>Uma transação aberta numa conexão própria do host, com o repositório do processo: as travas que ela toma duram até o fim dela.</summary>
internal sealed class TransacaoDoRepositorio : IAsyncDisposable
{
    private readonly AsyncServiceScope _escopo;
    private readonly IDbContextTransaction _transacao;

    private TransacaoDoRepositorio(AsyncServiceScope escopo, UniPlusDbContext banco, IDbContextTransaction transacao, IOptions<TravaDoProcessoOptions> opcoes)
    {
        _escopo = escopo;
        _transacao = transacao;
        Banco = banco;
        Processos = ProcessoSeletivoRepositoryDeTeste.Criar(banco, opcoes);
    }

    internal UniPlusDbContext Banco { get; }

    internal IServiceProvider Servicos => _escopo.ServiceProvider;

    internal ProcessoSeletivoRepository Processos { get; }

    /// <summary>O identificador da sessão no banco, para conferir quem espera por quem.</summary>
    internal int Pid => ApoioDoBloqueioDaBanca.PidDoBackend(Banco);

    /// <param name="servicos">Os serviços do host.</param>
    /// <param name="espera">O quanto esperar por trava retida; sem ele, o limite configurado no host.</param>
    internal static async Task<TransacaoDoRepositorio> IniciarAsync(IServiceProvider servicos, TimeSpan? espera = null)
    {
        AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        IOptions<TravaDoProcessoOptions> opcoes = espera is { } limite
            ? Options.Create(new TravaDoProcessoOptions { EsperaMaxima = limite })
            : escopo.ServiceProvider.GetRequiredService<IOptions<TravaDoProcessoOptions>>();
        return new TransacaoDoRepositorio(escopo, banco, await banco.Database.BeginTransactionAsync(), opcoes);
    }

    /// <summary>Trava a linha sem passar pelo repositório, como qualquer outro ponto que espera por uma trava.</summary>
    internal Task<int> TravarLinhaDiretoAsync(Guid processoId) =>
        Banco.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM selecao.processos_seletivos WHERE id = {processoId} FOR UPDATE");

    internal Task<int> DefinirLimiteDaEsperaAsync(string limite) =>
        Banco.Database.ExecuteSqlInterpolatedAsync($"SELECT set_config('lock_timeout', {limite}, true)");

    internal async Task<string> LimiteDaEsperaAsync() =>
        (await Banco.Database.SqlQuery<string>($"SELECT current_setting('lock_timeout') AS \"Value\"").ToListAsync()).Single();

    internal Task ConfirmarAsync() => _transacao.CommitAsync();

    public async ValueTask DisposeAsync()
    {
        await _transacao.DisposeAsync();
        await _escopo.DisposeAsync();
    }
}
