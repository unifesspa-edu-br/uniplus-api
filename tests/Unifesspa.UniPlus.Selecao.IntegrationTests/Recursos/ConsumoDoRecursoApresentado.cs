namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Events.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>
/// O consumidor do recurso recebido em uma transação própria, que o teste confirma ou desfaz quando quer. A transação que não foi
/// confirmada se desfaz no descarte.
/// </summary>
internal sealed class ConsumoDoRecursoApresentado : IAsyncDisposable
{
    private readonly UniPlusDbContext _contexto;
    private readonly IJulgamentosDeRecurso _julgamentos;
    private readonly IDbContextTransaction _transacao;

    private ConsumoDoRecursoApresentado(UniPlusDbContext contexto, IJulgamentosDeRecurso julgamentos, IDbContextTransaction transacao)
    {
        (_contexto, _julgamentos, _transacao) = (contexto, julgamentos, transacao);
    }

    /// <summary>Abre a transação no contexto, que passa a ser descartado por este consumo.</summary>
    internal static async Task<ConsumoDoRecursoApresentado> IniciarAsync(UniPlusDbContext contexto, IJulgamentosDeRecurso julgamentos) =>
        new(contexto, julgamentos, await contexto.Database.BeginTransactionAsync());

    internal Task ConsumirAsync(RecursoApresentado recurso) => RecursoApresentadoHandler.Handle(
        new RecursoApresentadoEvent(recurso.ProcessoSeletivoId, recurso.Id, recurso.ApresentadoEm),
        new ProcessoSeletivoRepository(_contexto, TimeProvider.System, Options.Create(new TravaDoProcessoOptions())),
        new AberturaDoJulgamento(_julgamentos, TimeProvider.System), _contexto, CancellationToken.None);

    internal Task ConfirmarAsync() => _transacao.CommitAsync();

    /// <summary>Espera o banco registrar outra sessão parada por uma linha que esta transação gravou.</summary>
    internal Task AguardarOutraSessaoEsperandoAsync() => SessaoEsperandoBloqueio.AguardarPorQuemRetemAsync(
        _contexto.Database.GetConnectionString() ?? throw new InvalidOperationException("O contexto do teste não tem conexão com o banco."),
        ((NpgsqlConnection)_contexto.Database.GetDbConnection()).ProcessID);

    public async ValueTask DisposeAsync()
    {
        await _transacao.DisposeAsync();
        await _contexto.DisposeAsync();
    }
}
