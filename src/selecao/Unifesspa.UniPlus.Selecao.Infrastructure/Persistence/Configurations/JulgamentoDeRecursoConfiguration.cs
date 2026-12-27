namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

internal sealed class JulgamentoDeRecursoConfiguration : IEntityTypeConfiguration<JulgamentoDeRecurso>
{
    public void Configure(EntityTypeBuilder<JulgamentoDeRecurso> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarIdentidade(builder);
        ConfigurarDecisaoContestada(builder);
        ConfigurarPartes(builder);
        ConfigurarVinculos(builder);
        ConfigurarIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<JulgamentoDeRecurso> builder) =>
        builder.ToTable("julgamentos_de_recurso", static tabela =>
        {
            tabela.HasComment("Julgamento, por uma banca, dos recursos de uma inscrição contra a mesma decisão. A linha nunca é alterada nem apagada.");
            tabela.HasCheckConstraint("ck_julgamentos_de_recurso_lugar", "num_nonnulls(tipo_fase_origem_id, etapa_processo_id) = 1");
            tabela.HasCheckConstraint("ck_julgamentos_de_recurso_alvo", "(tipo_do_alvo IS NULL) = (alvo IS NULL)");
            tabela.HasCheckConstraint("ck_julgamentos_de_recurso_anterior", "anterior_id <> id");
        });

    private static void ConfigurarIdentidade(EntityTypeBuilder<JulgamentoDeRecurso> builder)
    {
        builder.HasKey(julgamento => julgamento.Id);
        builder.HasAlternateKey(julgamento => new { julgamento.Id, julgamento.ProcessoSeletivoId, julgamento.InscricaoId })
            .HasName("uq_julgamentos_de_recurso_id_processo_inscricao");
        builder.HasAlternateKey(julgamento => new { julgamento.Id, julgamento.ProcessoSeletivoId })
            .HasName("uq_julgamentos_de_recurso_id_processo");
        builder.Property(julgamento => julgamento.Id).ValueGeneratedNever().HasComment("Identificador do julgamento.");
        builder.Property(julgamento => julgamento.ProcessoSeletivoId).HasComment("Processo seletivo da inscrição.");
        builder.Property(julgamento => julgamento.InscricaoId).HasComment("Inscrição de quem recorre.");
        builder.Property(julgamento => julgamento.AbertoEm).HasComment("Instante em que o julgamento foi aberto.");
        builder.Property(julgamento => julgamento.AnteriorId)
            .HasComment("Julgamento já decidido da mesma decisão contestada, ao qual este se segue; nulo no primeiro.");
        builder.Ignore(julgamento => julgamento.EncaminhamentoAtual);
        builder.Ignore(julgamento => julgamento.PropostaAtual);
        builder.Ignore(julgamento => julgamento.AtribuicaoVigente);
    }

    private static void ConfigurarDecisaoContestada(EntityTypeBuilder<JulgamentoDeRecurso> builder)
    {
        builder.Property(julgamento => julgamento.TipoFaseOrigemId).HasComment("Fase que tomou a decisão contestada; nulo quando foi uma etapa.");
        builder.Property(julgamento => julgamento.EtapaProcessoId).HasComment("Etapa que tomou a decisão contestada; nulo quando foi a fase.");
        builder.Property(julgamento => julgamento.TipoDeDecisao).HasMaxLength(MotivoDeDecisaoConfiguration.EnumMaxLength)
            .HasComment("Tipo da decisão contestada.");
        builder.Property(julgamento => julgamento.TipoDoAlvo).HasMaxLength(20)
            .HasComment("O que se contesta dentro da decisão; nulo quando se contesta a decisão inteira.");
        builder.Property(julgamento => julgamento.Alvo).HasMaxLength(40).HasComment("Item de avaliação ou área do ENEM contestada.");
        builder.Property(julgamento => julgamento.ChamadaId)
            .HasComment("Chamada em que a decisão foi tomada; nulo quando a decisão não é de uma chamada.");
        builder.Ignore(julgamento => julgamento.Contestada);
    }

    private static void ConfigurarPartes(EntityTypeBuilder<JulgamentoDeRecurso> builder)
    {
        builder.HasMany(julgamento => julgamento.Recursos).WithOne()
            .HasForeignKey(recurso => new { recurso.JulgamentoId, recurso.ProcessoSeletivoId, recurso.InscricaoId })
            .HasPrincipalKey(julgamento => new { julgamento.Id, julgamento.ProcessoSeletivoId, julgamento.InscricaoId })
            .HasConstraintName("fk_recursos_do_julgamento_julgamento").OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(julgamento => julgamento.Encaminhamentos).WithOne()
            .HasForeignKey(encaminhamento => new { encaminhamento.JulgamentoId, encaminhamento.ProcessoSeletivoId })
            .HasPrincipalKey(julgamento => new { julgamento.Id, julgamento.ProcessoSeletivoId })
            .HasConstraintName("fk_encaminhamentos_do_recurso_julgamento").OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(julgamento => julgamento.Propostas).WithOne().HasForeignKey(proposta => proposta.JulgamentoId)
            .HasConstraintName("fk_propostas_do_julgamento_julgamento").OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(julgamento => julgamento.Atribuicoes).WithOne().HasForeignKey(atribuicao => atribuicao.JulgamentoId)
            .HasConstraintName("fk_atribuicoes_do_julgamento_julgamento").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(julgamento => julgamento.Decisao).WithOne().HasForeignKey<DecisaoDeRecurso>(decisao => decisao.JulgamentoId)
            .HasConstraintName("fk_decisoes_de_recurso_julgamento").OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<JulgamentoDeRecurso> builder)
    {
        builder.HasOne<InscricaoRecord>().WithMany().HasForeignKey(julgamento => new { julgamento.InscricaoId, julgamento.ProcessoSeletivoId })
            .HasPrincipalKey(inscricao => new { inscricao.Id, inscricao.ProcessoSeletivoId })
            .HasConstraintName("fk_julgamentos_de_recurso_inscricao").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<JulgamentoDeRecurso>().WithMany()
            .HasForeignKey(julgamento => new { julgamento.AnteriorId, julgamento.ProcessoSeletivoId, julgamento.InscricaoId })
            .HasPrincipalKey(julgamento => new { julgamento.Id, julgamento.ProcessoSeletivoId, julgamento.InscricaoId })
            .HasConstraintName("fk_julgamentos_de_recurso_anterior").OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurarIndices(EntityTypeBuilder<JulgamentoDeRecurso> builder)
    {
        builder.HasIndex(julgamento => new
        {
            julgamento.InscricaoId,
            julgamento.TipoFaseOrigemId,
            julgamento.EtapaProcessoId,
            julgamento.TipoDeDecisao,
            julgamento.TipoDoAlvo,
            julgamento.Alvo,
            julgamento.ChamadaId,
        }).IsUnique().AreNullsDistinct(false).HasFilter("anterior_id IS NULL").HasDatabaseName(IJulgamentosDeRecurso.ChaveDaDecisaoContestada);
        builder.HasIndex(julgamento => new { julgamento.AnteriorId, julgamento.ProcessoSeletivoId, julgamento.InscricaoId }).IsUnique()
            .HasDatabaseName(IJulgamentosDeRecurso.ChaveDoJulgamentoAnterior);
        builder.HasIndex(julgamento => new { julgamento.InscricaoId, julgamento.ProcessoSeletivoId })
            .HasDatabaseName("ix_julgamentos_de_recurso_inscricao_processo");
    }
}
