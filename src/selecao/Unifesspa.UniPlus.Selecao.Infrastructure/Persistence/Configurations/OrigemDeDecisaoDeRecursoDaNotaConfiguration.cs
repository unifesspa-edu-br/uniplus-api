namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal sealed class OrigemDeDecisaoDeRecursoDaNotaConfiguration : IEntityTypeConfiguration<OrigemDeDecisaoDeRecursoDaNota>
{
    public void Configure(EntityTypeBuilder<OrigemDeDecisaoDeRecursoDaNota> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarRelacoes(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<OrigemDeDecisaoDeRecursoDaNota> builder)
    {
        builder.ToTable("origens_decisao_nota", t =>
        {
            t.HasComment("Origem dos lançamentos de nota feitos por decisão de recurso.");
            t.HasCheckConstraint("ck_origens_decisao_nota_tipo", "tipo_de_origem = 'DECISAO_DE_RECURSO'");
            t.HasCheckConstraint("ck_origens_decisao_nota_edicao", "edicao_codigo <> ''");
        });
        builder.HasKey(o => o.LancamentoId);
        builder.Property(o => o.LancamentoId).ValueGeneratedNever().HasComment("Identificador do lançamento da nota.");
        builder.Property(o => o.TipoDeOrigem).HasMaxLength(20).IsRequired().HasComment("Tipo de origem do lançamento.");
        builder.Property(o => o.DecisaoId).IsRequired().HasComment("Identificador da decisão de recurso.");
        builder.Property(o => o.EdicaoCodigo).HasMaxLength(60).IsRequired().HasComment("Edição do ENEM.");
        builder.Property(o => o.InscricaoId).IsRequired().HasComment("Identificador da inscrição.");
        builder.Property(o => o.EtapaProcessoId).IsRequired().HasComment("Identificador da etapa.");
        builder.Property(o => o.ItemCodigo).HasMaxLength(40).IsRequired().HasComment("Área do ENEM.");
    }

    private static void ConfigurarRelacoes(EntityTypeBuilder<OrigemDeDecisaoDeRecursoDaNota> builder)
    {
        builder.HasOne<LancamentoDeNota>().WithOne(l => l.OrigemDeDecisao)
            .HasForeignKey<OrigemDeDecisaoDeRecursoDaNota>(o => new { o.LancamentoId, o.TipoDeOrigem, o.InscricaoId, o.EtapaProcessoId, o.ItemCodigo })
            .HasPrincipalKey<LancamentoDeNota>(l => new { l.Id, l.TipoDeOrigem, l.InscricaoId, l.EtapaProcessoId, l.ItemCodigo })
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_origens_decisao_nota_lancamento");
        builder.HasOne<DecisaoDeRecurso>().WithMany().HasForeignKey(o => o.DecisaoId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_origens_decisao_nota_decisao");
        builder.HasIndex(o => new { o.DecisaoId, o.EdicaoCodigo, o.ItemCodigo }).IsUnique()
            .HasDatabaseName("ux_origens_decisao_nota_decisao_edicao_item");
        builder.HasIndex(o => new { o.LancamentoId, o.TipoDeOrigem, o.InscricaoId, o.EtapaProcessoId, o.ItemCodigo }).IsUnique()
            .HasDatabaseName("ux_origens_decisao_nota_lancamento");
    }
}
