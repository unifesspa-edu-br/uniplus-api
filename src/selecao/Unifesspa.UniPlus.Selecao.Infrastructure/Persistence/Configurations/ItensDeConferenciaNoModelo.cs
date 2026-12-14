namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Converters;

/// <summary>
/// O mapeamento dos itens de conferência de uma banca, igual para a banca da fase e para a da etapa: uma tabela chaveada pela
/// chave do item dentro da banca e, por item, uma tabela das modalidades da convocação a que ele se aplica. A posição única na
/// banca e a origem única por item são restrições adiadas, criadas por script.
/// </summary>
internal static class ItensDeConferenciaNoModelo
{
    private const string ChaveDoItem = "ItemChave";

    /// <param name="banca">O mapeamento da banca.</param>
    /// <param name="itens">A coleção dos itens de conferência.</param>
    /// <param name="tabela">A tabela dos itens.</param>
    /// <param name="tabelaDasModalidades">A tabela das modalidades de cada item.</param>
    /// <param name="donoId">A propriedade de sombra com o identificador da banca.</param>
    internal static void Configurar<TBanca>(
        EntityTypeBuilder<TBanca> banca, Expression<Func<TBanca, IEnumerable<ItemDeConferencia>?>> itens, string tabela, string tabelaDasModalidades, string donoId)
        where TBanca : class
    {
        ArgumentNullException.ThrowIfNull(banca);

        banca.OwnsMany(itens, item => ConfigurarItem(item, tabela, tabelaDasModalidades, donoId));
        banca.Navigation(itens).HasField("_itensDeConferencia").UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigurarItem<TBanca>(OwnedNavigationBuilder<TBanca, ItemDeConferencia> item, string tabela, string tabelaDasModalidades, string donoId)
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
        item.HasKey(donoId, nameof(ItemDeConferencia.Chave)).HasName($"pk_{tabela}");
        item.Property(i => i.Id).ValueGeneratedNever().HasComment("Identificador do item de conferência.");
        item.Property(i => i.Chave).HasConversion<ChaveLocalValueConverter>().HasColumnName("chave_local").HasMaxLength(ChaveLocal.ComprimentoMaximo)
            .IsRequired().HasComment("Referência do item dentro da banca, preservada ao editar ou mudar sua ordem.");
        item.Property(i => i.Texto).HasColumnName("texto").HasMaxLength(ItemDeConferencia.TextoMaxLength).IsRequired()
            .HasComment("Descrição do que a banca deve conferir.");
        item.Property(i => i.Posicao).HasColumnName("posicao")
            .HasComment("Ordem do item na lista da banca, começando em 1; não pode se repetir na mesma banca.");
        item.Property(i => i.FiltroDeModalidadesDeclarado).HasColumnName("filtro_de_modalidades_declarado").IsRequired()
            .HasComment("Indica se o item declarou as modalidades da convocação a que se aplica; sem declaração, vale para toda a banca, e declarado sem modalidades não vale para nenhuma.");
        item.OwnsMany(i => i.ModalidadesDaConvocacao, modalidade => ConfigurarModalidades(modalidade, tabelaDasModalidades, donoId));
        item.Navigation(i => i.ModalidadesDaConvocacao).HasField("_modalidadesDaConvocacao").UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigurarModalidades(OwnedNavigationBuilder<ItemDeConferencia, ModalidadeDaConvocacaoCopiada> modalidade, string tabela, string donoId)
    {
        modalidade.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        modalidade.ToTable(tabela, restricoes =>
        {
            restricoes.HasComment("Modalidades da convocação a que o item de conferência se aplica, copiadas do cadastro com o identificador de origem.");
            restricoes.HasCheckConstraint($"ck_{tabela}_origem_id", $"modalidade_origem_id <> '{ModalidadesDaBancaNoModelo.UuidVazio}'");
        });
        modalidade.Property<Guid>(donoId).HasColumnName("banca_id").HasComment("Identificador da banca que declara o item.");
        modalidade.Property<ChaveLocal>(ChaveDoItem).HasConversion<ChaveLocalValueConverter>().HasColumnName("item_chave").HasMaxLength(ChaveLocal.ComprimentoMaximo)
            .HasComment("Referência ao item de conferência ao qual a modalidade se aplica.");
        modalidade.WithOwner().HasForeignKey(donoId, ChaveDoItem).HasConstraintName($"fk_{tabela}_item");
        modalidade.HasKey(donoId, ChaveDoItem, nameof(ModalidadeDaConvocacaoCopiada.Codigo)).HasName($"pk_{tabela}");
        modalidade.Property(m => m.Codigo).HasColumnName("modalidade_codigo").HasMaxLength(ModalidadeDaConvocacaoCopiada.ComprimentoMaximoDoCodigo).IsRequired()
            .HasComment("Código da modalidade da convocação copiado do cadastro.");
        modalidade.Property(m => m.OrigemId).HasColumnName("modalidade_origem_id").IsRequired()
            .HasComment("Modalidade no cadastro de origem; não pode se repetir no mesmo item.");
        modalidade.HasIndex(m => m.OrigemId).HasDatabaseName($"ix_{tabela}_origem");
    }
}
