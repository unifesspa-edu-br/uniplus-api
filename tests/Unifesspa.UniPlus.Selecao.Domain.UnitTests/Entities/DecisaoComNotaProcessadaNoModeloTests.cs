namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

public sealed class DecisaoComNotaProcessadaNoModeloTests
{
    [Fact]
    public void Modelo_DecisaoProcessada_MapeiaTabelaEChaveDaDecisao()
    {
        DbContextOptions<Contexto> opcoes = new DbContextOptionsBuilder<Contexto>()
            .UseNpgsql("Host=localhost;Database=modelo;Username=x;Password=x").UseSnakeCaseNamingConvention().Options;
        using Contexto contexto = new(opcoes);
        IEntityType entidade = contexto.Model.FindEntityType(typeof(DecisaoComNotaProcessada))!;
        entidade.GetTableName().Should().Be("decisoes_com_nota_processadas");
        entidade.FindPrimaryKey()!.Properties.Select(p => p.Name).Should().Equal(nameof(DecisaoComNotaProcessada.DecisaoId));
        entidade.GetForeignKeys().Single().PrincipalEntityType.ClrType.Should().Be<DecisaoDeRecurso>();
    }

    [Fact]
    public void Registro_LeitorDasCorrecoes_UsaTempoDeVidaDoContexto()
    {
        ServiceCollection servicos = [];
        servicos.AddSelecaoInfrastructure();
        ServiceDescriptor registro = servicos.Single(s => s.ServiceType == typeof(ILeitorDasCorrecoesDoRecurso));
        registro.ImplementationType.Should().Be<LeitorDasCorrecoesDoRecurso>();
        registro.Lifetime.Should().Be(ServiceLifetime.Scoped);
    }

    private sealed class Contexto(DbContextOptions<Contexto> opcoes) : UniPlusDbContext(opcoes)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }
}
