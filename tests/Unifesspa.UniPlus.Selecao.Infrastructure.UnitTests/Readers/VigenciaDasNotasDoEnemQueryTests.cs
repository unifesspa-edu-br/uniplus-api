namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Readers;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

public sealed class VigenciaDasNotasDoEnemQueryTests
{
    [Fact]
    public void InscricoesVigentes_ComLancamentosEPosteriores_TraduzParaSql()
    {
        using Contexto contexto = CriarContexto();
        IQueryable<Guid> consulta = from lancamento in contexto.LancamentosDeNota
                                    join origem in contexto.Set<OrigemDeImportacaoDaNota>() on lancamento.Id equals origem.LancamentoId
                                    join presenca in VigenciaDasNotasDoEnem.InscricoesVigentes(contexto)
                                        on new { origem.LoteId, lancamento.InscricaoId } equals new { presenca.LoteId, presenca.InscricaoId }
                                    select lancamento.Id;

        string sql = consulta.ToQueryString();

        sql.Should().Contain("UNION").And.Contain("NOT EXISTS").And.Contain("ordem_de_registro");
    }

    [Fact]
    public void InscricoesVigentes_ComparacaoDaInscricao_NaoAcrescentaAlternativaParaNulos()
    {
        using Contexto contexto = CriarContexto();

        string sql = VigenciaDasNotasDoEnem.InscricoesVigentes(contexto).ToQueryString();

        sql.Should().Contain("inscricao_id IS NOT NULL").And.NotContain("IS NULL");
    }

    [Fact]
    public void SemPresencaNoEscopo_InscritosEConflitos_ProcuraCadaInscricaoSemJuntarAsTabelas()
    {
        using Contexto contexto = CriarContexto();

        string sql = VigenciaDasNotasDoEnem.SemPresencaNoEscopo(
            contexto, contexto.Inscricoes, Guid.CreateVersion7(), Guid.CreateVersion7(), "2025").ToQueryString();

        sql.Should().Contain("NOT EXISTS").And.NotContain("UNION").And.NotContain("inscricao_id IS NULL");
    }

    [Fact]
    public void ConflitosVigentes_SoConflitos_NaoJuntaAsInscricoesComNota()
    {
        using Contexto contexto = CriarContexto();

        string sql = VigenciaDasNotasDoEnem.ConflitosVigentes(contexto).ToQueryString();

        sql.Should().Contain("NOT EXISTS").And.NotContain("UNION").And.NotContain("inscricao_id IS NULL");
    }

    private static Contexto CriarContexto() => new(new DbContextOptionsBuilder<Contexto>()
        .UseNpgsql("Host=modelo-sem-banco;Database=modelo").UseSnakeCaseNamingConvention().Options);

    private sealed class Contexto(DbContextOptions<Contexto> options) : UniPlusDbContext(options)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }
}
