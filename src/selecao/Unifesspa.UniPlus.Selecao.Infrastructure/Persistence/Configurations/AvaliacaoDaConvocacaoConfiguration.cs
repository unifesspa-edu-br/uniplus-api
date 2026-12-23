namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class AvaliacaoDaConvocacaoConfiguration : IEntityTypeConfiguration<AvaliacaoDaConvocacao>
{
    public void Configure(EntityTypeBuilder<AvaliacaoDaConvocacao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarEncaminhamento(builder);
        ConfigurarQuemAvalia(builder);
        ConfigurarAtribuicaoVigente(builder);
        ConfigurarParecerVigente(builder);
        builder.Property(a => a.SituacaoDaPreAnalise).HasMaxLength(9)
            .HasComment("Situação da pré-análise, vazia sem conclusão de quem está com o cadastro, depois da devolução e nas bancas que não a fazem.");
        // Concorrência otimista pela coluna de sistema xmin (ADR-0119).
        builder.Property<uint>("Version").IsRowVersion();
    }

    private static void ConfigurarTabela(EntityTypeBuilder<AvaliacaoDaConvocacao> builder)
    {
        builder.ToTable("avaliacoes_da_convocacao", static tabela =>
        {
            tabela.HasComment("Avaliação de cada convocação pela banca que a recebeu.");
            tabela.HasCheckConstraint("ck_avaliacoes_da_convocacao_quem_avalia", "num_nonnulls(designacao_id, atribuicao_vigente_id) IN (0, 2)");
            tabela.HasCheckConstraint("ck_avaliacoes_da_convocacao_pre_analise",
                $"situacao_da_pre_analise IN ({SqlDosCodigosDeContrato.Lista<SituacaoDaPreAnalise>()})");
            tabela.HasCheckConstraint("ck_avaliacoes_da_convocacao_pre_analise_quem_avalia",
                "situacao_da_pre_analise IS NULL OR (parecer_vigente_id IS NULL AND atribuicao_vigente_id IS NOT NULL)");
        });
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Identificador da avaliação.");
    }

    private static void ConfigurarEncaminhamento(EntityTypeBuilder<AvaliacaoDaConvocacao> builder)
    {
        builder.Property(a => a.EncaminhamentoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Encaminhamento avaliado.");
        builder.HasOne<EncaminhamentoDaConvocacao>().WithOne().HasForeignKey<AvaliacaoDaConvocacao>(a => a.EncaminhamentoId)
            .HasConstraintName("fk_avaliacoes_da_convocacao_encaminhamento").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => a.EncaminhamentoId).IsUnique().HasDatabaseName("ux_avaliacoes_da_convocacao_encaminhamento");
    }

    private static void ConfigurarQuemAvalia(EntityTypeBuilder<AvaliacaoDaConvocacao> builder)
    {
        builder.Property(a => a.DesignacaoId)
            .HasComment("Designação de quem avalia agora, vazia enquanto ninguém recebeu o cadastro.");
        builder.HasOne<DesignacaoNaBanca>().WithMany().HasForeignKey(a => a.DesignacaoId)
            .HasConstraintName("fk_avaliacoes_da_convocacao_designacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => a.DesignacaoId).HasFilter("designacao_id IS NOT NULL")
            .HasDatabaseName("ix_avaliacoes_da_convocacao_designacao");
    }

    private static void ConfigurarAtribuicaoVigente(EntityTypeBuilder<AvaliacaoDaConvocacao> builder)
    {
        builder.Property(a => a.AtribuicaoVigenteId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Atribuição que deu o cadastro a quem avalia agora, da mesma avaliação e da mesma designação.");
        builder.HasOne<AtribuicaoDaAvaliacao>().WithMany().HasForeignKey(a => new { a.AtribuicaoVigenteId, a.Id, a.DesignacaoId })
            .HasPrincipalKey(t => new { t.Id, t.AvaliacaoId, t.DesignacaoId })
            .HasConstraintName("fk_avaliacoes_da_convocacao_atribuicao_vigente").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => new { a.AtribuicaoVigenteId, a.Id, a.DesignacaoId })
            .HasDatabaseName("ix_avaliacoes_da_convocacao_atribuicao_vigente");
    }

    // A designação entra no primeiro vínculo para o banco recusar passar a outra pessoa um cadastro com parecer vigente. Na banca que
    // vota, a avaliação não tem designação e esse vínculo não se confere: o segundo garante que o parecer é da própria avaliação.
    private static void ConfigurarParecerVigente(EntityTypeBuilder<AvaliacaoDaConvocacao> builder)
    {
        builder.Property(a => a.ParecerVigenteId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Parecer que vale, assinado por quem avalia agora, vazio enquanto o cadastro está em análise ou depois de devolvido.");
        builder.HasOne<ParecerDaBanca>().WithMany().HasForeignKey(a => new { a.ParecerVigenteId, a.Id, a.DesignacaoId })
            .HasPrincipalKey(p => new { p.Id, p.AvaliacaoId, p.DesignacaoId })
            .HasConstraintName("fk_avaliacoes_da_convocacao_parecer_vigente").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ParecerDaBanca>().WithMany().HasForeignKey(a => new { a.ParecerVigenteId, a.Id })
            .HasPrincipalKey(p => new { p.Id, p.AvaliacaoId })
            .HasConstraintName("fk_avaliacoes_da_convocacao_parecer_da_avaliacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => new { a.ParecerVigenteId, a.Id, a.DesignacaoId }).HasFilter("parecer_vigente_id IS NOT NULL")
            .HasDatabaseName("ix_avaliacoes_da_convocacao_parecer_vigente");
    }
}
