namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

/// <summary>O documento ligado a um recurso, preenchido pelo modelo de persistência, sem banco.</summary>
internal static class DocumentoDeRecursoDeTeste
{
    public static void LigarAoRecurso(ApresentacaoDeDocumento documento)
    {
        DbContextOptions<Contexto> opcoes = new DbContextOptionsBuilder<Contexto>()
            .UseNpgsql("Host=modelo-sem-banco;Database=modelo;Username=x;Password=x").Options;
        using Contexto contexto = new(opcoes);
        contexto.Entry(documento).Property(static d => d.RecursoId).CurrentValue = Guid.CreateVersion7();
    }

    private sealed class Contexto(DbContextOptions<Contexto> opcoes) : UniPlusDbContext(opcoes)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }
}
