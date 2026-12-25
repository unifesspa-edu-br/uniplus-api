namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Conferencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class ItemDaEscolhaDaListaDeConferenciaConfiguration : IEntityTypeConfiguration<ItemDaEscolhaDaListaDeConferencia>
{
    public void Configure(EntityTypeBuilder<ItemDaEscolhaDaListaDeConferencia> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("itens_da_escolha_de_lista", static tabela =>
            tabela.HasComment("Cópia dos itens da lista escolhida, na ordem do cadastro. Só recebe inclusão."));
        builder.HasKey(item => new { item.EscolhaId, item.Posicao }).HasName("pk_itens_da_escolha_de_lista");
        ConfigurarColunas(builder);
    }

    private static void ConfigurarColunas(EntityTypeBuilder<ItemDaEscolhaDaListaDeConferencia> builder)
    {
        builder.Property(item => item.EscolhaId).HasComment("Escolha a que o item pertence.");
        builder.Property(item => item.Posicao).ValueGeneratedNever().HasComment("Posição do item na lista, a partir de 1.");
        builder.Property(item => item.Chave).HasConversion<ChaveLocalValueConverter>().HasMaxLength(ChaveLocal.ComprimentoMaximo)
            .IsRequired().HasComment("Chave do item na lista.");
        builder.Property(item => item.Texto).HasMaxLength(TextoDoItemDeConferencia.ComprimentoMaximo).IsRequired()
            .HasComment("Texto do item, no momento da escolha.");
        builder.HasIndex(item => new { item.EscolhaId, item.Chave }).IsUnique()
            .HasDatabaseName("ux_itens_da_escolha_de_lista_chave");
    }
}
