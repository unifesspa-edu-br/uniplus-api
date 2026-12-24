namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

/// <summary>O modelo do EF que a Seleção contribui, montado sem abrir conexão com o banco.</summary>
internal static class ModeloDaSelecao
{
    private static readonly Lazy<IModel> Montado = new(Montar);

    public static IProperty Propriedade(Type entidade, string nome)
    {
        ArgumentNullException.ThrowIfNull(entidade);

        return Montado.Value.FindEntityType(entidade)?.FindProperty(nome)
            ?? throw new InvalidOperationException($"A propriedade {entidade.Name}.{nome} não está no modelo.");
    }

    public static IProperty PropriedadeDoTipoProprio(Type entidade, string navegacao, string nome) =>
        Entidade(entidade).FindNavigation(navegacao)!.TargetEntityType.FindProperty(nome)!;

    public static IEntityType Entidade(Type entidade)
    {
        ArgumentNullException.ThrowIfNull(entidade);

        return Montado.Value.FindEntityType(entidade)
            ?? throw new InvalidOperationException($"A entidade {entidade.Name} não está no modelo.");
    }

    /// <summary>As colunas da tabela do esquema da Seleção, inclusive as dos tipos próprios gravados na mesma tabela.</summary>
    public static IReadOnlyList<ColunaDoModelo> Colunas(string tabela)
    {
        StoreObjectIdentifier objeto = StoreObjectIdentifier.Table(tabela, "selecao");
        return [.. Montado.Value.GetEntityTypes().SelectMany(static e => e.GetProperties())
            .Select(p => (Propriedade: p, Nome: p.GetColumnName(objeto)))
            .Where(static c => c.Nome is not null)
            .Select(c => new ColunaDoModelo(c.Nome!, c.Propriedade.IsColumnNullable(objeto), c.Propriedade.GetComment(objeto), c.Propriedade.GetMaxLength()))
            .DistinctBy(static c => c.Nome)];
    }

    public static IProperty PropriedadeDaColuna(string tabela, string coluna)
    {
        StoreObjectIdentifier objeto = StoreObjectIdentifier.Table(tabela, "selecao");
        return Montado.Value.GetEntityTypes().SelectMany(static entidade => entidade.GetProperties())
            .First(propriedade => propriedade.GetColumnName(objeto) == coluna);
    }

    /// <summary>O índice da tabela pelo nome que ele tem no banco, com as colunas que ele cobre.</summary>
    public static IndiceDoModelo Indice(string tabela, string nome)
    {
        StoreObjectIdentifier objeto = StoreObjectIdentifier.Table(tabela, "selecao");

        return Montado.Value.GetEntityTypes().SelectMany(static e => e.GetIndexes())
            .Where(i => i.GetDatabaseName(objeto) == nome)
            .Select(i => new IndiceDoModelo(i.IsUnique, i.GetFilter(), [.. i.Properties.Select(p => p.GetColumnName(objeto)!)]))
            .Single();
    }

    public static string SqlDaRestricao(Type entidade, string nome) =>
        Montado.Value.FindEntityType(entidade)!.GetCheckConstraints().Single(c => c.Name == nome).Sql;

    public static string? ComentarioDaTabela(Type entidade) => Montado.Value.FindEntityType(entidade)?.GetComment();

    /// <summary>Um contexto que rastreia entidades, mas não tem banco para onde gravar.</summary>
    public static UniPlusDbContext ContextoSemBanco() => new ContextoDaSelecao(new DbContextOptionsBuilder<ContextoDaSelecao>()
        .UseNpgsql("Host=modelo-sem-banco;Database=modelo;Username=x;Password=x")
        .UseSnakeCaseNamingConvention()
        .Options);

    private static IModel Montar()
    {
        using UniPlusDbContext contexto = ContextoSemBanco();

        return contexto.GetService<IDesignTimeModel>().Model;
    }

    private sealed class ContextoDaSelecao(DbContextOptions<ContextoDaSelecao> opcoes) : UniPlusDbContext(opcoes)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }
}

/// <summary>O que o modelo diz de uma coluna da tabela: o nome, se aceita nulo, o comentário e a largura máxima do texto.</summary>
internal sealed record ColunaDoModelo(string Nome, bool Anulavel, string? Comentario, int? LarguraMaxima);

/// <summary>O que o modelo diz de um índice da tabela: se é único, o filtro e as colunas que ele cobre.</summary>
internal sealed record IndiceDoModelo(bool Unico, string? Filtro, IReadOnlyList<string> Colunas);
