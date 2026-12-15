namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Conferencia;

internal static class ItensDaListaDeConferenciaNoModelo
{
    internal static void Configurar(EntityTypeBuilder<ListaDeConferencia> lista)
    {
        lista.OwnsMany(l => l.Itens, ConfigurarItem);
        lista.Navigation(l => l.Itens).HasField("_itens").UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigurarItem(OwnedNavigationBuilder<ListaDeConferencia, ItemDaListaDeConferencia> item)
    {
        item.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        item.ToTable("itens_da_lista_de_conferencia", "configuracao", tabela =>
        {
            tabela.HasComment("Itens da lista de conferência na ordem declarada.");
            tabela.HasCheckConstraint("ck_itens_da_lista_de_conferencia_posicao", "posicao >= 1");
        });
        item.WithOwner().HasForeignKey("lista_id").HasConstraintName("fk_itens_da_lista_de_conferencia_lista");
        item.Property<Guid>("lista_id").HasComment("Identificador da lista.");
        item.HasKey(i => i.Id).HasName("pk_itens_da_lista_de_conferencia");
        MapearColunas(item);
        CondicoesDaListaNoModelo.Configurar(item);
    }

    private static void MapearColunas(OwnedNavigationBuilder<ListaDeConferencia, ItemDaListaDeConferencia> item)
    {
        item.Property(i => i.Id).ValueGeneratedNever().HasComment("Identificador do item.");
        item.Property(i => i.Chave).HasConversion<ChaveLocalValueConverter>().HasColumnName("chave_local").HasMaxLength(ChaveLocal.ComprimentoMaximo).IsRequired().HasComment("Chave do item na lista.");
        item.HasIndex("lista_id", nameof(ItemDaListaDeConferencia.Chave)).IsUnique().HasDatabaseName("ux_itens_da_lista_de_conferencia_chave");
        item.Property(i => i.Texto).HasMaxLength(TextoDoItemDeConferencia.ComprimentoMaximo).IsRequired().HasComment("Texto do item.");
        item.Property(i => i.Posicao).IsRequired().HasComment("Posição do item na lista.");
        item.Property(i => i.CondicoesDeclaradas).IsRequired().HasComment("Indica se há declaração de condições.");
        item.Ignore(i => i.Predicado);
    }
}
