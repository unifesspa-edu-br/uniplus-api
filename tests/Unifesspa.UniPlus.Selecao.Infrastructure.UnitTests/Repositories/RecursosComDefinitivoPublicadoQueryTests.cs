namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Repositories;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

public sealed class RecursosComDefinitivoPublicadoQueryTests
{
    [Fact(DisplayName = "O SQL da consulta contém os trechos esperados")]
    public void Consulta_DoAto_GeraSqlComTrechosEsperados()
    {
        using Contexto contexto = CriarContexto();

        string sql = JulgamentosDoDefinitivoRepository.Consulta(contexto, Guid.CreateVersion7()).ToQueryString();

        sql.Should().Contain("julgamentos_do_definitivo").And.Contain("recursos_do_julgamento")
            .And.Contain("decisoes_recorridas").And.Contain("recursos_apresentados")
            .And.Contain("versoes_do_recurso").And.Contain("NOT EXISTS").And.Contain("DISTINCT")
            .And.Contain("ORDER BY").And.Contain("ato_id").And.Contain("resultado_cifrado");
    }

    private static Contexto CriarContexto() => new(new DbContextOptionsBuilder<Contexto>()
        .UseNpgsql("Host=modelo-sem-banco;Database=modelo").UseSnakeCaseNamingConvention().Options);

    private sealed class Contexto(DbContextOptions<Contexto> options) : UniPlusDbContext(options)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }
}
