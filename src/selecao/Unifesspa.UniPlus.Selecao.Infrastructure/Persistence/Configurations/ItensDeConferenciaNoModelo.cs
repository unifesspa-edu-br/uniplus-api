namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Converters;

/// <summary>
/// O mapeamento dos itens de conferência de uma banca, igual para a banca da fase e para a da etapa: uma tabela chaveada pela
/// chave do item dentro da banca. A posição única na banca é uma restrição adiada, criada por script.
/// </summary>
internal static class ItensDeConferenciaNoModelo
{
    /// <param name="banca">O mapeamento da banca.</param>
    /// <param name="itens">A coleção dos itens de conferência.</param>
    /// <param name="tabela">A tabela dos itens.</param>
    /// <param name="donoId">A propriedade de sombra com o identificador da banca.</param>
    internal static void Configurar<TBanca>(
        EntityTypeBuilder<TBanca> banca, Expression<Func<TBanca, IEnumerable<ItemDeConferencia>?>> itens, string tabela, string donoId)
        where TBanca : class
    {
        ArgumentNullException.ThrowIfNull(banca);

        banca.OwnsMany(itens, item => ConfigurarItem(item, tabela, donoId));
        banca.Navigation(itens).HasField("_itensDeConferencia").UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigurarItem<TBanca>(OwnedNavigationBuilder<TBanca, ItemDeConferencia> item, string tabela, string donoId)
        where TBanca : class
    {
        item.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        item.ToTable(tabela, restricoes =>
        {
            restricoes.HasComment("Itens que a banca de conferência verifica, na ordem declarada.");
            restricoes.HasCheckConstraint($"ck_{tabela}_posicao", "posicao >= 1");
        });
        item.WithOwner().HasForeignKey(donoId).HasConstraintName($"fk_{tabela}_banca");
        item.Property<Guid>(donoId).HasComment("Identificador da banca que declara o item.");
        item.HasKey(i => i.Id).HasName($"pk_{tabela}");
        item.Property(i => i.Id).ValueGeneratedNever().HasComment("Identificador do item de conferência.");
        item.Property(i => i.Chave).HasConversion<ChaveLocalValueConverter>().HasColumnName("chave_local").HasMaxLength(ChaveLocal.ComprimentoMaximo)
            .IsRequired().HasComment("Referência do item dentro da banca, preservada ao editar ou mudar sua ordem.");
        item.Property(i => i.Texto).HasColumnName("texto").HasMaxLength(ItemDeConferencia.TextoMaxLength).IsRequired()
            .HasComment("Descrição do que a banca deve conferir.");
        item.Property(i => i.CondicoesDeclaradas).IsRequired().HasComment("Indica se o item declara condições de aplicação.");
        item.Ignore(i => i.Predicado);
        CondicoesDoItemNoModelo.Configurar(item);
        item.Property(i => i.Posicao).HasColumnName("posicao")
            .HasComment("Ordem do item na lista da banca, começando em 1; não pode se repetir na mesma banca.");
    }
}
