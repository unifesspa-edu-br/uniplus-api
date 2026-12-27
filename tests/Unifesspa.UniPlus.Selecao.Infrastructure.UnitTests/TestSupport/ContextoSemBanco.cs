namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

using System.Data;
using System.Data.Common;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

/// <summary>O contexto da Seleção sem banco: guarda os comandos e as transações em vez de enviá-los, e toda consulta volta vazia.</summary>
internal sealed class ContextoSemBanco : UniPlusDbContext
{
    private readonly RegistroDoBanco _registro;

    private ContextoSemBanco(DbContextOptions<ContextoSemBanco> opcoes, RegistroDoBanco registro) : base(opcoes) => _registro = registro;

    internal IReadOnlyList<string> Comandos => _registro.Comandos;
    internal IReadOnlyList<TransacaoSemBanco> Transacoes => _registro.Transacoes;

    protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];

    internal static ContextoSemBanco Criar()
    {
        RegistroDoBanco registro = new([], []);
        return new(new DbContextOptionsBuilder<ContextoSemBanco>().UseNpgsql("Host=sem-banco;Database=modelo").UseSnakeCaseNamingConvention()
            .AddInterceptors(new ConexaoSemBanco(), new ComandosSemBanco(registro), new TransacoesSemBanco(registro)).Options, registro);
    }

    private sealed record RegistroDoBanco(List<string> Comandos, List<TransacaoSemBanco> Transacoes);

    private sealed class ConexaoSemBanco : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());
    }

    private sealed class ComandosSemBanco(RegistroDoBanco registro) : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            registro.Comandos.Add(command.CommandText);
            return ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(0));
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            registro.Comandos.Add(command.CommandText);
            using DataTable vazia = new();
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(vazia.CreateDataReader()));
        }
    }

    private sealed class TransacoesSemBanco(RegistroDoBanco registro) : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
            DbConnection connection, TransactionStartingEventData eventData, InterceptionResult<DbTransaction> result, CancellationToken cancellationToken = default)
        {
            TransacaoSemBanco transacao = new(connection);
            registro.Transacoes.Add(transacao);
            return ValueTask.FromResult(InterceptionResult<DbTransaction>.SuppressWithResult(transacao));
        }
    }
}

internal sealed class TransacaoSemBanco(DbConnection conexao) : DbTransaction
{
    internal bool Confirmada { get; private set; }

    public override IsolationLevel IsolationLevel => IsolationLevel.ReadCommitted;

    protected override DbConnection DbConnection => conexao;

    public override void Commit() => Confirmada = true;

    public override void Rollback()
    {
    }
}
