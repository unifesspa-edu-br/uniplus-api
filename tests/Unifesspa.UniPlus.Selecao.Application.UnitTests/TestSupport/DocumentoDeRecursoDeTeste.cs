namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

/// <summary>O que só o banco grava no documento de recurso, preenchido pelo modelo de persistência, sem banco.</summary>
internal static class DocumentoDeRecursoDeTeste
{
    public static void LigarAoRecurso(ApresentacaoDeDocumento documento) =>
        Preencher(documento, static d => d.RecursoId, Guid.CreateVersion7());

    internal static void Preencher<TEntidade, TValor>(TEntidade entidade, Expression<Func<TEntidade, TValor>> propriedade, TValor valor)
        where TEntidade : class
    {
        DbContextOptions<Contexto> opcoes = new DbContextOptionsBuilder<Contexto>()
            .UseNpgsql("Host=modelo-sem-banco;Database=modelo;Username=x;Password=x").Options;
        using Contexto contexto = new(opcoes);
        contexto.Entry(entidade).Property(propriedade).CurrentValue = valor;
    }

    private sealed class Contexto(DbContextOptions<Contexto> opcoes) : UniPlusDbContext(opcoes)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }
}
