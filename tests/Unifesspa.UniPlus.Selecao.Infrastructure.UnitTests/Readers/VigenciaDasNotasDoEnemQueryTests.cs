namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Readers;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

public sealed class VigenciaDasNotasDoEnemQueryTests
{
    [Fact]
    public void InscricoesVigentes_ComLancamentosEPosteriores_TraduzParaSql()
    {
        using Contexto contexto = CriarContexto();
        IQueryable<Guid> consulta = from lancamento in contexto.LancamentosDeNota
                                    join presenca in VigenciaDasNotasDoEnem.InscricoesVigentes(contexto)
                                        on new { lancamento.LoteId, lancamento.InscricaoId } equals new { presenca.LoteId, presenca.InscricaoId }
                                    select lancamento.Id;

        string sql = consulta.ToQueryString();

        sql.Should().Contain("UNION").And.Contain("NOT EXISTS").And.Contain("ordem_de_registro");
    }

    [Fact]
    public void PresencasDoEscopo_ComInscricoesSemLinha_TraduzParaSql()
    {
        using Contexto contexto = CriarContexto();
        Guid processoId = Guid.NewGuid();
        Guid etapaId = Guid.NewGuid();
        const string edicao = "2024";
        IQueryable<PresencaNoLote> presencas = VigenciaDasNotasDoEnem.PresencasDoEscopo(contexto, processoId, etapaId, edicao);
        IQueryable<Guid> consulta = InscritosDaEdicaoDoEnem.DaEdicao(contexto, processoId, edicao)
            .Where(inscricao => !presencas.Any(presenca => presenca.InscricaoId == inscricao.Id))
            .Select(inscricao => inscricao.Id);

        string sql = consulta.ToQueryString();

        sql.Should().Contain("UNION").And.Contain("NOT EXISTS");
    }

    private static Contexto CriarContexto() => new(new DbContextOptionsBuilder<Contexto>()
        .UseNpgsql("Host=modelo-sem-banco;Database=modelo").UseSnakeCaseNamingConvention().Options);

    private sealed class Contexto(DbContextOptions<Contexto> options) : UniPlusDbContext(options)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }
}
