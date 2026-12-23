namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Configuração EF Core dos itens do edital que um parecer sobre a classificação aponta como descumpridos.</summary>
public sealed class ItemDescumpridoDoParecerConfiguration : IEntityTypeConfiguration<ItemDescumpridoDoParecer>
{
    public void Configure(EntityTypeBuilder<ItemDescumpridoDoParecer> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        builder.ToTable("itens_descumpridos_do_parecer", tabela =>
        {
            tabela.HasComment("Itens do edital que um parecer desfavorável sobre a classificação aponta como descumpridos. Só recebe linhas.");
            tabela.HasCheckConstraint("ck_itens_descumpridos_do_parecer_ordem", "ordem >= 1");
            tabela.HasCheckConstraint("ck_itens_descumpridos_do_parecer_item", "item <> '' AND item = btrim(item)");
        });
        builder.HasKey(i => new { i.ParecerId, i.Ordem }).HasName("pk_itens_descumpridos_do_parecer");
        builder.Property(i => i.ParecerId).HasComment("Parecer que aponta o item.");
        builder.Property(i => i.Ordem).ValueGeneratedNever().HasComment("Posição do item no parecer, a partir de 1.");
        builder.Property(i => i.Item).HasMaxLength(ItensDoEditalDescumpridos.TamanhoMaximoDoItem).IsRequired()
            .HasComment("Item do edital como a banca o informou, sem espaços nas pontas.");
        builder.HasIndex(i => new { i.ParecerId, i.Item }).IsUnique().HasDatabaseName("ux_itens_descumpridos_do_parecer_item");
    }
}
