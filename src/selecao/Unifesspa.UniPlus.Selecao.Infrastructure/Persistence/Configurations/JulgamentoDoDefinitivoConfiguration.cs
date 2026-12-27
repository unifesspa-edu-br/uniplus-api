namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal sealed class JulgamentoDoDefinitivoConfiguration : IEntityTypeConfiguration<JulgamentoDoDefinitivo>
{
    public void Configure(EntityTypeBuilder<JulgamentoDoDefinitivo> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("julgamentos_do_definitivo", tabela => tabela.HasComment("Julgamentos que compõem o resultado definitivo. Só recebe inclusão."));
        builder.HasKey(j => j.Id);
        ConfigurarColunas(builder);
        ConfigurarVinculos(builder);
    }

    private static void ConfigurarColunas(EntityTypeBuilder<JulgamentoDoDefinitivo> builder)
    {
        builder.Property(j => j.Id).ValueGeneratedNever().HasComment("Identificador do registro.");
        builder.Property(j => j.AtoId).HasComment("Ato que publicou o resultado definitivo.");
        builder.Property(j => j.ProcessoSeletivoId).HasComment("Processo seletivo da publicação e do julgamento.");
        builder.Property(j => j.ChamadaId).HasComment("Chamada da publicação e do julgamento; nula quando não há chamada.");
        builder.Property(j => j.InscricaoId).HasComment("Inscrição de quem recorreu.");
        builder.Property(j => j.JulgamentoId).HasComment("Julgamento que compõe o resultado.");
        builder.Property<string>("Papel").HasColumnType("text").HasComputedColumnSql("'DEFINITIVO'::text", stored: true)
            .HasComment("Papel definitivo exigido da publicação.");
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<JulgamentoDoDefinitivo> builder)
    {
        builder.HasOne<JulgamentoDeRecurso>().WithMany()
            .HasForeignKey(j => new { j.JulgamentoId, j.ProcessoSeletivoId, j.InscricaoId })
            .HasPrincipalKey(j => new { j.Id, j.ProcessoSeletivoId, j.InscricaoId })
            .HasConstraintName("fk_julgamentos_do_definitivo_julgamento").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(j => new { j.JulgamentoId, j.ProcessoSeletivoId, j.InscricaoId })
            .HasDatabaseName("ix_julgamentos_do_definitivo_julgamento_processo_inscricao");
        builder.HasIndex(j => new { j.AtoId, j.JulgamentoId }).IsUnique().HasDatabaseName("ux_julgamentos_do_definitivo_ato_julgamento");
        builder.HasIndex(j => new { j.JulgamentoId, j.AtoId }).HasDatabaseName("ix_julgamentos_do_definitivo_julgamento_ato");
        builder.HasIndex(j => new { j.InscricaoId, j.AtoId }).HasDatabaseName("ix_julgamentos_do_definitivo_inscricao_ato");
    }
}
