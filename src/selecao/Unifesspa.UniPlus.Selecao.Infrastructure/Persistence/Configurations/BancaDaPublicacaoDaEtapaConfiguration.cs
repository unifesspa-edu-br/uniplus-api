namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Converters;

public sealed class BancaDaPublicacaoDaEtapaConfiguration : IEntityTypeConfiguration<BancaDaPublicacaoDaEtapa>
{
    public void Configure(EntityTypeBuilder<BancaDaPublicacaoDaEtapa> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("bancas_da_publicacao_da_etapa", tabela =>
        {
            tabela.HasComment("Bancas que publicam um item previsto da etapa, na ordem da lista.");
            tabela.HasCheckConstraint("ck_bancas_da_publicacao_da_etapa_posicao", "posicao >= 1");
        });
        builder.HasKey(v => new { v.PublicacaoPrevistaId, v.Chave }).HasName("pk_bancas_da_publicacao_da_etapa");
        ConfigurarColunas(builder);
        ConfigurarRelacionamentosEIndices(builder);
    }

    private static void ConfigurarColunas(EntityTypeBuilder<BancaDaPublicacaoDaEtapa> builder)
    {
        builder.Property(v => v.PublicacaoPrevistaId).HasComment("Identificador da publicação prevista.");
        builder.Property(v => v.Chave).HasConversion<ChaveLocalValueConverter>().HasColumnName("banca_chave").HasMaxLength(ChaveLocal.ComprimentoMaximo)
            .IsRequired().HasComment("Nome-chave da banca que publica, escrito no documento de configuração; identifica a linha na lista.");
        builder.Property(v => v.BancaId).HasComment("Banca que publica, quando cadastrada no processo; vazio quando a banca foi retirada.");
        builder.Property(v => v.Posicao).HasComment("Posição da banca na lista das que publicam, começando em 1.");
    }

    private static void ConfigurarRelacionamentosEIndices(EntityTypeBuilder<BancaDaPublicacaoDaEtapa> builder)
    {
        builder.HasOne<ProdutoDaEtapa>().WithMany(p => p.BancasQuePublicam).HasForeignKey(v => v.PublicacaoPrevistaId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_bancas_da_publicacao_da_etapa_publicacao");
        builder.HasOne<IdentidadeDaBanca>().WithMany().HasForeignKey(v => v.BancaId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_bancas_da_publicacao_da_etapa_banca");
        // A restrição única adiada correspondente é criada pelo script 011.
        builder.HasIndex(v => new { v.PublicacaoPrevistaId, v.BancaId })
            .IsUnique().HasDatabaseName("ux_bancas_da_publicacao_da_etapa_banca");
        builder.HasIndex(v => v.BancaId).HasDatabaseName("ix_bancas_da_publicacao_da_etapa_banca");
    }
}
