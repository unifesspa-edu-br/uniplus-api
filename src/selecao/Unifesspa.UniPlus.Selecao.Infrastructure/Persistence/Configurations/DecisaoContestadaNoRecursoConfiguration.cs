namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal sealed class DecisaoContestadaNoRecursoConfiguration : IEntityTypeConfiguration<DecisaoContestadaNoRecurso>
{
    public void Configure(EntityTypeBuilder<DecisaoContestadaNoRecurso> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarVinculoComORecurso(builder);
        ConfigurarDecisao(builder);
        ConfigurarIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<DecisaoContestadaNoRecurso> builder) =>
        builder.ToTable("decisoes_recorridas", static tabela =>
        {
            tabela.HasComment("Decisão que um recurso contesta. Entra com uma versão do recurso e nunca é alterada nem apagada.");
            tabela.HasCheckConstraint("ck_decisoes_recorridas_lugar", "num_nonnulls(tipo_fase_origem_id, etapa_processo_id) = 1");
            tabela.HasCheckConstraint("ck_decisoes_recorridas_alvo", "(tipo_do_alvo IS NULL) = (alvo IS NULL)");
            tabela.HasCheckConstraint("ck_decisoes_recorridas_versao", "versao_em_que_entrou >= 1");
        });

    private static void ConfigurarVinculoComORecurso(EntityTypeBuilder<DecisaoContestadaNoRecurso> builder)
    {
        builder.HasKey(decisao => decisao.Id);
        builder.HasAlternateKey(decisao => new { decisao.Id, decisao.ProcessoSeletivoId, decisao.InscricaoId })
            .HasName("uq_decisoes_recorridas_id_processo_inscricao");
        builder.Property(decisao => decisao.Id).ValueGeneratedNever().HasComment("Identificador da decisão contestada no recurso.");
        builder.Property(decisao => decisao.RecursoId).HasComment("Recurso que contesta a decisão.");
        builder.Property(decisao => decisao.ProcessoSeletivoId).HasComment("Processo seletivo do recurso.");
        builder.Property(decisao => decisao.InscricaoId).HasComment("Inscrição do recurso.");
        builder.Property(decisao => decisao.VersaoEmQueEntrou).HasComment("Número da versão do recurso em que a decisão passou a ser contestada.");
    }

    private static void ConfigurarDecisao(EntityTypeBuilder<DecisaoContestadaNoRecurso> builder)
    {
        builder.Property(decisao => decisao.TipoFaseOrigemId).HasComment("Fase que tomou a decisão; nulo quando foi uma etapa.");
        builder.Property(decisao => decisao.EtapaProcessoId).HasComment("Etapa que tomou a decisão; nulo quando foi a fase.");
        builder.Property(decisao => decisao.TipoDeDecisao).HasMaxLength(MotivoDeDecisaoConfiguration.EnumMaxLength).HasComment("Tipo da decisão.");
        builder.Property(decisao => decisao.TipoDoAlvo).HasMaxLength(20)
            .HasComment("O que o recurso contesta dentro da decisão; nulo quando contesta a decisão inteira.");
        builder.Property(decisao => decisao.Alvo).HasMaxLength(40).HasComment("Item de avaliação ou área do ENEM contestada.");
        builder.Property(decisao => decisao.ChamadaId).HasComment("Chamada em que a decisão foi tomada; nulo quando a decisão não é de uma chamada.");
        builder.Ignore(decisao => decisao.Decisao);
    }

    private static void ConfigurarIndices(EntityTypeBuilder<DecisaoContestadaNoRecurso> builder)
    {
        builder.HasIndex(decisao => new
        {
            decisao.RecursoId,
            decisao.TipoFaseOrigemId,
            decisao.EtapaProcessoId,
            decisao.TipoDeDecisao,
            decisao.TipoDoAlvo,
            decisao.Alvo,
            decisao.ChamadaId,
        }).IsUnique().AreNullsDistinct(false).HasDatabaseName("ux_decisoes_recorridas_recurso_decisao");
        builder.HasIndex(decisao => new { decisao.RecursoId, decisao.ProcessoSeletivoId, decisao.InscricaoId })
            .HasDatabaseName("ix_decisoes_recorridas_recurso_processo_inscricao");
    }
}
