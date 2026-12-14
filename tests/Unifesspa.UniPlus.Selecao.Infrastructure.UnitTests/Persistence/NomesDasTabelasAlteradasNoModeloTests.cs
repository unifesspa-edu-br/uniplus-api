namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

public sealed class NomesDasTabelasAlteradasNoModeloTests
{
    private static readonly string[] Tabelas =
    [
        "bancas", "bancas_da_etapa", "bancas_requeridas", "designacoes_na_banca", "portarias_de_designacao",
        "processos_seletivos", "substituicoes_na_banca", "termos_assinados_da_banca",
    ];

    [Fact]
    public void Nomes_DasTabelasAlteradas_RespeitamPrefixoETamanho()
    {
        ITable[] tabelas = MontarModelo().GetRelationalModel().Tables
            .Where(tabela => tabela.Schema == "selecao" && Tabelas.Contains(tabela.Name)).ToArray();
        tabelas.Select(tabela => tabela.Name).Should().BeEquivalentTo(Tabelas);
        string[] infratores = tabelas.SelectMany(tabela => Nomes(tabela)
            .Where(item => !item.Nome.StartsWith($"{item.Tipo}_{tabela.Name}_", StringComparison.Ordinal)
                || Encoding.UTF8.GetByteCount(item.Nome) > 63)
            .Select(item => $"{tabela.Schema}.{tabela.Name}: {item.Nome}"))
            .Distinct().Order().ToArray();
        infratores.Should().BeEmpty("os nomes devem conter o tipo e a tabela completos e ter no máximo 63 bytes: {0}",
            string.Join(", ", infratores));
    }

    private static IEnumerable<(string Nome, string Tipo)> Nomes(ITable tabela) =>
        tabela.Indexes.Select(indice => (indice.Name, indice.IsUnique ? "ux" : "ix"))
            .Concat(tabela.ForeignKeyConstraints.Select(chave => (chave.Name, "fk")))
            .Concat(tabela.EntityTypeMappings.Select(mapeamento => mapeamento.TypeBase).OfType<IEntityType>()
                .SelectMany(entidade => entidade.GetCheckConstraints()).Select(check => (check.Name!, "ck")));

    private static IModel MontarModelo()
    {
        DbContextOptionsBuilder<Contexto> opcoes = new DbContextOptionsBuilder<Contexto>()
            .UseNpgsql("Host=modelo-sem-banco;Database=modelo;Username=x;Password=x")
            .UseSnakeCaseNamingConvention().ReplaceService<IModelCustomizer, CustomizadorSemTruncamento>();
        using Contexto contexto = new(opcoes.Options);
        return contexto.GetService<IDesignTimeModel>().Model;
    }

    private sealed class Contexto(DbContextOptions<Contexto> opcoes) : UniPlusDbContext(opcoes)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }

    private sealed class CustomizadorSemTruncamento(ModelCustomizerDependencies dependencias) : RelationalModelCustomizer(dependencias)
    {
        public override void Customize(ModelBuilder modelBuilder, DbContext context)
        {
            ArgumentNullException.ThrowIfNull(modelBuilder);
            modelBuilder.Model.SetMaxIdentifierLength(1024);
            base.Customize(modelBuilder, context);
        }
    }
}
