namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class ResultadoDaAvaliacaoConfiguration : IEntityTypeConfiguration<ResultadoDaAvaliacao>
{
    public void Configure(EntityTypeBuilder<ResultadoDaAvaliacao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarColunas(builder);
        ConfigurarAtoEAvaliacao(builder);
        ConfigurarParecer(builder);
        ConfigurarPresenca(builder);
        ConfigurarConvocacaoSemEnvio(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<ResultadoDaAvaliacao> builder)
    {
        builder.ToTable("resultados_das_avaliacoes", static tabela =>
        {
            tabela.HasComment("O parecer ou a falta de envio que sustenta cada resultado em cada publicação do preliminar da chamada. Só recebe inclusão.");
            tabela.HasCheckConstraint("ck_resultados_das_avaliacoes_origem",
                $"origem IN ({SqlDosCodigosDeContrato.Lista<OrigemDoResultadoDaAvaliacao>()})");
            tabela.HasCheckConstraint("ck_resultados_das_avaliacoes_parecer", "(origem = 'PARECER') = (parecer_id IS NOT NULL)");
            tabela.HasCheckConstraint("ck_resultados_das_avaliacoes_presenca", "(origem = 'FALTA') = (presenca_id IS NOT NULL)");
            tabela.HasCheckConstraint("ck_resultados_das_avaliacoes_avaliacao", "(origem = 'SEM_ENVIO') = (avaliacao_id IS NULL)");
            tabela.HasCheckConstraint("ck_resultados_das_avaliacoes_convocacao",
                "num_nonnulls(avaliacao_id, convocacao_id) = 1 AND (convocacao_id IS NULL) = (inscricao_id IS NULL)");
        });
        builder.HasKey(r => r.Id);
    }

    private static void ConfigurarColunas(EntityTypeBuilder<ResultadoDaAvaliacao> builder)
    {
        builder.Property(r => r.Id).ValueGeneratedNever().HasComment("Identificador do resultado.");
        builder.Property(r => r.AtoId).HasComment("Ato que publicou o preliminar da chamada.");
        builder.Property(r => r.AvaliacaoId).HasComment("Avaliação cujo resultado foi publicado, vazia quando a pessoa não concluiu o envio.");
        // Fica sem cifra porque o banco a lê para conferir o parecer e a falta de envio.
        builder.Property(r => r.Origem).HasMaxLength(20).ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Se o resultado vem do parecer da banca ou da falta de envio no prazo.");
        builder.Property(r => r.ParecerId)
            .HasComment("Parecer da mesma avaliação que valia na publicação, vazio quando a pessoa não concluiu o envio.");
        builder.Property(r => r.PresencaId).HasComment("Registro de falta à sessão que valia na publicação.");
        builder.Property(r => r.ConvocacaoId)
            .HasComment("Convocação do Ingresso de quem não concluiu o envio, sem chave estrangeira. Vazia quando há avaliação.");
        builder.Property(r => r.InscricaoId).HasComment("Inscrição de quem não concluiu o envio. Vazia quando há avaliação.");
    }

    private static void ConfigurarAtoEAvaliacao(EntityTypeBuilder<ResultadoDaAvaliacao> builder)
    {
        builder.HasOne<AtoDoProcesso>().WithMany().HasForeignKey(r => r.AtoId)
            .HasConstraintName("fk_resultados_das_avaliacoes_ato").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AvaliacaoDaConvocacao>().WithMany().HasForeignKey(r => r.AvaliacaoId)
            .HasConstraintName("fk_resultados_das_avaliacoes_avaliacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => new { r.AtoId, r.AvaliacaoId }).IsUnique().HasFilter("avaliacao_id IS NOT NULL")
            .HasDatabaseName("ux_resultados_das_avaliacoes_ato_avaliacao");
        builder.HasIndex(r => r.AvaliacaoId).HasDatabaseName("ix_resultados_das_avaliacoes_avaliacao");
    }

    private static void ConfigurarParecer(EntityTypeBuilder<ResultadoDaAvaliacao> builder)
    {
        builder.HasOne<ParecerDaBanca>().WithMany().HasForeignKey(r => new { r.ParecerId, r.AvaliacaoId })
            .HasPrincipalKey(p => new { p.Id, p.AvaliacaoId })
            .HasConstraintName("fk_resultados_das_avaliacoes_parecer").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => new { r.ParecerId, r.AvaliacaoId }).HasFilter("parecer_id IS NOT NULL")
            .HasDatabaseName("ix_resultados_das_avaliacoes_parecer");
    }

    private static void ConfigurarConvocacaoSemEnvio(EntityTypeBuilder<ResultadoDaAvaliacao> builder)
    {
        builder.HasOne<InscricaoRecord>().WithMany().HasForeignKey(r => r.InscricaoId)
            .HasConstraintName("fk_resultados_das_avaliacoes_inscricao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => new { r.AtoId, r.ConvocacaoId }).IsUnique().HasFilter("convocacao_id IS NOT NULL")
            .HasDatabaseName("ux_resultados_das_avaliacoes_ato_convocacao");
        builder.HasIndex(r => new { r.AtoId, r.InscricaoId }).IsUnique().HasFilter("inscricao_id IS NOT NULL")
            .HasDatabaseName("ux_resultados_das_avaliacoes_ato_inscricao");
        builder.HasIndex(r => r.InscricaoId).HasFilter("inscricao_id IS NOT NULL")
            .HasDatabaseName("ix_resultados_das_avaliacoes_inscricao");
    }

    private static void ConfigurarPresenca(EntityTypeBuilder<ResultadoDaAvaliacao> builder)
    {
        builder.HasOne<PresencaNaSessao>().WithMany().HasForeignKey(r => r.PresencaId)
            .HasConstraintName("fk_resultados_das_avaliacoes_presenca").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => r.PresencaId).HasFilter("presenca_id IS NOT NULL")
            .HasDatabaseName("ix_resultados_das_avaliacoes_presenca");
    }
}
