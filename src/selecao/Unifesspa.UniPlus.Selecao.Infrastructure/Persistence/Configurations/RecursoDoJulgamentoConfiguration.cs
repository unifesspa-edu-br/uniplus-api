namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal sealed class RecursoDoJulgamentoConfiguration : IEntityTypeConfiguration<RecursoDoJulgamento>
{
    public void Configure(EntityTypeBuilder<RecursoDoJulgamento> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("recursos_do_julgamento", static tabela => tabela.HasComment(
            "Decisão recorrida que um julgamento reúne. Cada uma entra em um só julgamento, e a linha nunca é alterada nem apagada."));
        ConfigurarColunas(builder);
        ConfigurarVinculo(builder);
    }

    private static void ConfigurarColunas(EntityTypeBuilder<RecursoDoJulgamento> builder)
    {
        builder.HasKey(recurso => recurso.Id);
        builder.Property(recurso => recurso.Id).ValueGeneratedNever().HasComment("Identificador do registro.");
        builder.Property(recurso => recurso.JulgamentoId).HasComment("Julgamento que reúne a decisão recorrida.");
        builder.Property(recurso => recurso.DecisaoRecorridaId).HasComment("Decisão contestada em um recurso apresentado.");
        builder.Property(recurso => recurso.ProcessoSeletivoId).HasComment("Processo seletivo do julgamento e do recurso.");
        builder.Property(recurso => recurso.InscricaoId).HasComment("Inscrição do julgamento e do recurso.");
    }

    private static void ConfigurarVinculo(EntityTypeBuilder<RecursoDoJulgamento> builder)
    {
        builder.HasOne<DecisaoContestadaNoRecurso>().WithMany()
            .HasForeignKey(recurso => new { recurso.DecisaoRecorridaId, recurso.ProcessoSeletivoId, recurso.InscricaoId })
            .HasPrincipalKey(decisao => new { decisao.Id, decisao.ProcessoSeletivoId, decisao.InscricaoId })
            .HasConstraintName("fk_recursos_do_julgamento_decisao_recorrida").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(recurso => new { recurso.DecisaoRecorridaId, recurso.ProcessoSeletivoId, recurso.InscricaoId }).IsUnique()
            .HasDatabaseName(IJulgamentosDeRecurso.ChaveDaDecisaoRecorrida);
        builder.HasIndex(recurso => new { recurso.JulgamentoId, recurso.ProcessoSeletivoId, recurso.InscricaoId })
            .HasDatabaseName("ix_recursos_do_julgamento_julgamento");
    }
}
