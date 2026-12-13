namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class BancaDaPublicacaoDaEtapaConfiguration : IEntityTypeConfiguration<BancaDaPublicacaoDaEtapa>
{
    public void Configure(EntityTypeBuilder<BancaDaPublicacaoDaEtapa> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("bancas_da_publicacao_da_etapa", tabela => tabela.HasComment("Bancas que publicam um item previsto da etapa."));
        builder.HasKey(v => new { v.PublicacaoPrevistaId, v.BancaId }).HasName("pk_bancas_da_publicacao_da_etapa");
        builder.Property(v => v.PublicacaoPrevistaId).HasComment("Identificador da publicação prevista.");
        builder.Property(v => v.BancaId).HasComment("Identificador da banca publicadora.");
        builder.HasOne<ProdutoDaEtapa>().WithMany().HasForeignKey(v => v.PublicacaoPrevistaId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_bancas_da_publicacao_da_etapa_publicacao");
        builder.HasOne<IdentidadeDaBanca>().WithMany().HasForeignKey(v => v.BancaId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_bancas_da_publicacao_da_etapa_banca");
        builder.HasIndex(v => new { v.BancaId, v.PublicacaoPrevistaId }).HasDatabaseName("ix_bancas_da_publicacao_da_etapa_banca");
    }
}
