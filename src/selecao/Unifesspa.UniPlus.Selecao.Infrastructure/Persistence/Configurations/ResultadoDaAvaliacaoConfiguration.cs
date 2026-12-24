namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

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
    }

    private static void ConfigurarTabela(EntityTypeBuilder<ResultadoDaAvaliacao> builder)
    {
        builder.ToTable("resultados_das_avaliacoes", static tabela =>
        {
            tabela.HasComment("O que sustenta o resultado de cada avaliação em cada publicação do preliminar da chamada. Só recebe inclusão.");
            tabela.HasCheckConstraint("ck_resultados_das_avaliacoes_origem",
                $"origem IN ({SqlDosCodigosDeContrato.Lista<OrigemDoResultadoDaAvaliacao>()})");
        });
        builder.HasKey(r => r.Id);
    }

    private static void ConfigurarColunas(EntityTypeBuilder<ResultadoDaAvaliacao> builder)
    {
        builder.Property(r => r.Id).ValueGeneratedNever().HasComment("Identificador do resultado.");
        builder.Property(r => r.AtoId).HasComment("Ato que publicou o preliminar da chamada.");
        builder.Property(r => r.AvaliacaoId).HasComment("Avaliação cujo resultado foi publicado.");
        // Fica sem cifra porque o banco confere os valores aceitos.
        builder.Property(r => r.Origem).HasMaxLength(20).ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("De onde vem o resultado: o parecer da banca.");
        builder.Property(r => r.ParecerId).HasComment("Parecer da mesma avaliação que valia na publicação.");
    }

    private static void ConfigurarAtoEAvaliacao(EntityTypeBuilder<ResultadoDaAvaliacao> builder)
    {
        builder.HasOne<AtoDoProcesso>().WithMany().HasForeignKey(r => r.AtoId)
            .HasConstraintName("fk_resultados_das_avaliacoes_ato").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AvaliacaoDaConvocacao>().WithMany().HasForeignKey(r => r.AvaliacaoId)
            .HasConstraintName("fk_resultados_das_avaliacoes_avaliacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => new { r.AtoId, r.AvaliacaoId }).IsUnique().HasDatabaseName("ux_resultados_das_avaliacoes_ato_avaliacao");
        builder.HasIndex(r => r.AvaliacaoId).HasDatabaseName("ix_resultados_das_avaliacoes_avaliacao");
    }

    private static void ConfigurarParecer(EntityTypeBuilder<ResultadoDaAvaliacao> builder)
    {
        builder.HasOne<ParecerDaBanca>().WithMany().HasForeignKey(r => new { r.ParecerId, r.AvaliacaoId })
            .HasPrincipalKey(p => new { p.Id, p.AvaliacaoId })
            .HasConstraintName("fk_resultados_das_avaliacoes_parecer").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => new { r.ParecerId, r.AvaliacaoId }).HasDatabaseName("ix_resultados_das_avaliacoes_parecer");
    }
}
