namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Data.Common;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>
/// Os comandos que as duas travas mandam ao banco, sem banco: a do processo sempre antes da do cálculo da classificação, e as duas com o
/// mesmo limite de espera, devolvido em seguida.
/// </summary>
public sealed class TravasDoProcessoEDoCalculoTests
{
    private const string Processo = "SELECT 1 FROM selecao.processos_seletivos WHERE id = @p1 FOR SHARE;";
    private const string Calculo = "(hashtextextended('selecao.calculo_da_classificacao:' || @p1::text, 0));";
    private readonly ComandosSemBanco _comandos = new();

    [Fact(DisplayName = "Quem calcula toma a trava compartilhada do processo e depois a exclusiva do cálculo")]
    public async Task TravarParaCalcular_ProcessoEDepoisCalculoExclusivo()
    {
        await TravarAsync(static (processos, id) => processos.TravarParaCalcularAClassificacaoAsync(id));

        _comandos.Textos.Should().SatisfyRespectively(
            static primeiro => primeiro.Should().Contain(Processo),
            static segundo => segundo.Should().Contain($"SELECT pg_advisory_xact_lock{Calculo}"));
    }

    [Fact(DisplayName = "Quem muda a inscrição toma a trava compartilhada do processo e depois a compartilhada do cálculo")]
    public async Task TravarParaMudarAInscricao_ProcessoEDepoisCalculoCompartilhado()
    {
        await TravarAsync(static (processos, id) => processos.TravarParaMudarAInscricaoAsync(id));

        _comandos.Textos.Should().SatisfyRespectively(
            static primeiro => primeiro.Should().Contain(Processo),
            static segundo => segundo.Should().Contain($"SELECT pg_advisory_xact_lock_shared{Calculo}"));
    }

    [Fact(DisplayName = "As duas travas esperam o limite configurado e devolvem o que a transação já tinha")]
    public async Task Travas_ComOLimiteDeEspera()
    {
        await TravarAsync(static (processos, id) => processos.TravarParaCalcularAClassificacaoAsync(id));

        _comandos.Limites.Should().Equal("300", "300");
        _comandos.Textos.Should().AllSatisfy(static texto => texto.TrimEnd().Should()
            .EndWith("SELECT set_config('lock_timeout', current_setting('uniplus.lock_timeout_anterior'), true)"));
    }

    private async Task TravarAsync(Func<ProcessoSeletivoRepository, Guid, Task> travar)
    {
        await using Contexto contexto = new(new DbContextOptionsBuilder<Contexto>().UseNpgsql("Host=sem-banco;Database=modelo")
            .UseSnakeCaseNamingConvention().AddInterceptors(new ConexaoSemBanco(), _comandos).Options);
        await travar(new(contexto, TimeProvider.System, Options.Create(new TravaDoProcessoOptions { EsperaMaxima = TimeSpan.FromMilliseconds(300) })), Guid.CreateVersion7());
    }

    private sealed class Contexto(DbContextOptions<Contexto> opcoes) : UniPlusDbContext(opcoes)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }

    private sealed class ConexaoSemBanco : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());
    }

    private sealed class ComandosSemBanco : DbCommandInterceptor
    {
        public List<string> Textos { get; } = [];

        public List<object?> Limites { get; } = [];

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Textos.Add(command.CommandText);
            Limites.Add(command.Parameters[0].Value);
            return ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(0));
        }
    }
}
