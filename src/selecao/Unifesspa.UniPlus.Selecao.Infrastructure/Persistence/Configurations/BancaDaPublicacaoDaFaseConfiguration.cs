namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class BancaDaPublicacaoDaFaseConfiguration : IEntityTypeConfiguration<BancaDaPublicacaoDaFase>
{
    public void Configure(EntityTypeBuilder<BancaDaPublicacaoDaFase> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("bancas_da_publicacao_da_fase", tabela => tabela.HasComment("Bancas que publicam um item previsto da fase."));
        builder.HasKey(v => new { v.PublicacaoPrevistaId, v.BancaId }).HasName("pk_bancas_da_publicacao_da_fase");
        builder.Property(v => v.PublicacaoPrevistaId).HasComment("Identificador da publicação prevista.");
        builder.Property(v => v.BancaId).HasComment("Identificador da banca publicadora.");
        builder.HasOne<ProdutoDaFase>().WithMany().HasForeignKey(v => v.PublicacaoPrevistaId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_bancas_da_publicacao_da_fase_publicacao");
        builder.HasOne<IdentidadeDaBanca>().WithMany().HasForeignKey(v => v.BancaId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_bancas_da_publicacao_da_fase_banca");
        builder.HasIndex(v => new { v.BancaId, v.PublicacaoPrevistaId }).HasDatabaseName("ix_bancas_da_publicacao_da_fase_banca");
    }
}
