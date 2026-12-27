namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal sealed class OrigemDeImportacaoDaNotaConfiguration : IEntityTypeConfiguration<OrigemDeImportacaoDaNota>
{
    public void Configure(EntityTypeBuilder<OrigemDeImportacaoDaNota> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        builder.ToTable("origens_importacao_nota", t =>
        {
            t.HasComment("Origem dos lançamentos de nota feitos por importação.");
            t.HasCheckConstraint("ck_origens_importacao_nota_tipo", "tipo_de_origem = 'IMPORTACAO'");
        });
        builder.HasKey(o => o.LancamentoId);
        builder.Property(o => o.LancamentoId).ValueGeneratedNever().HasComment("Identificador do lançamento da nota.");
        builder.Property(o => o.TipoDeOrigem).HasMaxLength(20).IsRequired().HasComment("Tipo de origem do lançamento.");
        builder.Property(o => o.LoteId).HasColumnName("importacao_id").IsRequired().HasComment("Identificador da importação.");
        builder.Property(o => o.InscricaoId).IsRequired().HasComment("Identificador da inscrição.");
        builder.Property(o => o.EtapaProcessoId).IsRequired().HasComment("Identificador da etapa.");
        builder.Property(o => o.ItemCodigo).HasMaxLength(40).IsRequired().HasComment("Área do ENEM.");
        builder.HasOne<LancamentoDeNota>().WithOne(l => l.OrigemDeImportacao)
            .HasForeignKey<OrigemDeImportacaoDaNota>(o => new { o.LancamentoId, o.TipoDeOrigem, o.InscricaoId, o.EtapaProcessoId, o.ItemCodigo })
            .HasPrincipalKey<LancamentoDeNota>(l => new { l.Id, l.TipoDeOrigem, l.InscricaoId, l.EtapaProcessoId, l.ItemCodigo })
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_origens_importacao_nota_lancamento");
        builder.HasOne<LoteDeNotasDoEnem>().WithMany().HasForeignKey(o => new { o.LoteId, o.EtapaProcessoId })
            .HasPrincipalKey(l => new { l.Id, l.EtapaProcessoId }).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_origens_importacao_nota_importacao");
        builder.HasOne<InscritoDoLoteDeNotas>().WithMany().HasForeignKey(o => new { o.LoteId, o.InscricaoId })
            .HasPrincipalKey(i => new { i.LoteId, i.InscricaoId }).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_origens_importacao_nota_inscrito");
        builder.HasIndex(o => new { o.LoteId, o.EtapaProcessoId })
            .HasDatabaseName("ix_origens_importacao_nota_importacao_etapa");
        builder.HasIndex(o => new { o.LoteId, o.InscricaoId, o.ItemCodigo }).IsUnique()
            .HasDatabaseName("ux_origens_importacao_nota_importacao_inscricao_item");
        builder.HasIndex(o => new { o.LancamentoId, o.TipoDeOrigem, o.InscricaoId, o.EtapaProcessoId, o.ItemCodigo }).IsUnique()
            .HasDatabaseName("ux_origens_importacao_nota_lancamento");
    }
}
