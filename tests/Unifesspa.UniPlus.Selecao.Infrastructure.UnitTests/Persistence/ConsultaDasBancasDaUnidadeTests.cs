namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Authorization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

/// <summary>A consulta do lugar da banca se traduz numa só instrução e procura a cadastrada pela origem dela.</summary>
public sealed class ConsultaDasBancasDaUnidadeTests
{
    [Theory(DisplayName = "A banca está no lugar em que ela, ou a origem dela, é declarada")]
    [InlineData(false, "bancas_requeridas")]
    [InlineData(true, "bancas_da_etapa")]
    public void BancasNoLugar_ProcuraPelaOrigem(bool naEtapa, string tabela)
    {
        using Contexto contexto = new(new DbContextOptionsBuilder<Contexto>()
            .UseNpgsql("Host=modelo-sem-banco;Database=modelo").UseSnakeCaseNamingConvention().Options);

        string sql = BancasNoLugar.Consultar(contexto, Guid.CreateVersion7(),
            (Guid.CreateVersion7(), naEtapa ? Guid.CreateVersion7() : null), [Guid.CreateVersion7(), Guid.CreateVersion7()]).ToQueryString();

        sql.Should().Contain("COALESCE(b.banca_de_origem_id, b.id)").And.Contain(tabela);
    }

    private sealed class Contexto(DbContextOptions<Contexto> options) : UniPlusDbContext(options)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }
}
