namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

public sealed class ReenvioDaDecisaoSobreNotaNoModeloTests
{
    [Fact]
    public void Modelo_Reenvio_MapeiaChaveVinculoEIndice()
    {
        DbContextOptions<Contexto> opcoes = new DbContextOptionsBuilder<Contexto>()
            .UseNpgsql("Host=localhost;Database=modelo;Username=x;Password=x").UseSnakeCaseNamingConvention().Options;
        using Contexto contexto = new(opcoes);
        IEntityType entidade = contexto.Model.FindEntityType(typeof(ReenvioDaDecisaoSobreNota))!;
        entidade.GetTableName().Should().Be("reenvios_da_decisao_sobre_nota");
        entidade.FindPrimaryKey()!.Properties.Single().Name.Should().Be(nameof(ReenvioDaDecisaoSobreNota.Id));
        entidade.GetForeignKeys().Single().PrincipalEntityType.ClrType.Should().Be<DecisaoDeRecurso>();
        entidade.GetForeignKeys().Single().DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
        entidade.GetIndexes().Single().Properties.Select(p => p.Name).Should().Equal(nameof(ReenvioDaDecisaoSobreNota.DecisaoId), nameof(ReenvioDaDecisaoSobreNota.ReenviadaEm));
    }

    private sealed class Contexto(DbContextOptions<Contexto> opcoes) : UniPlusDbContext(opcoes)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }
}
