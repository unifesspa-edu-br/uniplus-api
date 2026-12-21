namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DecisaoDoConflitoDoInepConfiguration : IEntityTypeConfiguration<DecisaoDoConflitoDoInep>
{
    public void Configure(EntityTypeBuilder<DecisaoDoConflitoDoInep> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarPropriedades(builder);
        ConfigurarDescricoes(builder);
        ConfigurarVinculos(builder);
        ConfigurarEncadeamento(builder);
        ConfigurarIndices(builder);
        ConfigurarIndicesDeApoio(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<DecisaoDoConflitoDoInep> builder)
    {
        builder.ToTable("decisoes_do_conflito_do_inep", tabela =>
        {
            tabela.HasComment("Escolha da linha que vale para cada oferta de curso em um conflito do retorno do INEP, nunca alterada nem apagada, só substituída por uma escolha nova.");
            tabela.HasCheckConstraint("ck_decisoes_do_conflito_do_inep_substitui", "substitui_id <> id");
            tabela.HasCheckConstraint("ck_decisoes_do_conflito_do_inep_cifra", RestricaoDoTextoCifrado.Tamanho("justificativa_cifrada"));
        });
        builder.HasKey(decisao => decisao.Id);
    }

    private static void ConfigurarPropriedades(EntityTypeBuilder<DecisaoDoConflitoDoInep> builder)
    {
        builder.Property(decisao => decisao.Id).ValueGeneratedNever();
        builder.Property(decisao => decisao.Justificativa).HasColumnName("justificativa_cifrada")
            .HasConversion(valor => valor.ParaBytes(), valor => TextoSensivelCifrado.Reidratar(valor))
            .HasColumnType("bytea").ClassificaComo(ClassificacaoDeProtecao.Identificador).IsRequired();
        builder.Property(decisao => decisao.DecididoPor).HasMaxLength(255).IsRequired();
        builder.Property(decisao => decisao.DecididoPorNome).HasMaxLength(255);
        builder.Property(decisao => decisao.DecididoEm).HasColumnType("timestamp with time zone");
    }

    private static void ConfigurarDescricoes(EntityTypeBuilder<DecisaoDoConflitoDoInep> builder)
    {
        builder.Property(decisao => decisao.Id).HasComment("Identificador da decisão.");
        builder.Property(decisao => decisao.OcorrenciaId).HasComment("Ocorrência de conflito à qual a escolha se refere.");
        builder.Property(decisao => decisao.OfertaCursoId).HasComment("Oferta de curso para a qual foi feita a escolha.");
        builder.Property(decisao => decisao.LinhaDoConflitoId).HasComment("Linha escolhida, cujas notas valem para a oferta de curso.");
        builder.Property(decisao => decisao.Justificativa).HasComment("Justificativa da escolha, guardada cifrada.");
        builder.Property(decisao => decisao.DecididoPor).HasComment("Conta de quem tomou a decisão.");
        builder.Property(decisao => decisao.DecididoPorNome).HasComment("Nome de quem tomou a decisão, quando informado.");
        builder.Property(decisao => decisao.DecididoEm).HasComment("Data e hora da decisão.");
        builder.Property(decisao => decisao.BancaId).HasComment("Banca que tomou a decisão.");
        builder.Property(decisao => decisao.VersaoConfiguracaoId).HasComment("Versão da configuração do processo em que a decisão foi tomada.");
        builder.Property(decisao => decisao.SubstituiId).HasComment("Decisão vigente que esta substitui, para a mesma ocorrência e oferta de curso, vazia na primeira decisão.");
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<DecisaoDoConflitoDoInep> builder)
    {
        builder.HasOne<AvaliacaoDoConflito>().WithMany().HasForeignKey(decisao => new { decisao.LinhaDoConflitoId, decisao.OfertaCursoId })
            .HasPrincipalKey(avaliacao => new { avaliacao.LinhaDoConflitoId, avaliacao.OfertaCursoId })
            .HasConstraintName("fk_decisoes_do_conflito_do_inep_avaliacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<LinhaDoConflitoDoRetorno>().WithMany().HasForeignKey(decisao => new { decisao.LinhaDoConflitoId, decisao.OcorrenciaId })
            .HasPrincipalKey(linha => new { linha.Id, linha.OcorrenciaId })
            .HasConstraintName("fk_decisoes_do_conflito_do_inep_linha_ocorrencia").OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurarEncadeamento(EntityTypeBuilder<DecisaoDoConflitoDoInep> builder)
    {
        builder.HasAlternateKey(decisao => new { decisao.Id, decisao.OcorrenciaId, decisao.OfertaCursoId })
            .HasName("uq_decisoes_do_conflito_do_inep_ocorrencia_curso");
        builder.HasOne<DecisaoDoConflitoDoInep>().WithMany()
            .HasForeignKey(decisao => new { decisao.SubstituiId, decisao.OcorrenciaId, decisao.OfertaCursoId })
            .HasPrincipalKey(decisao => new { decisao.Id, decisao.OcorrenciaId, decisao.OfertaCursoId })
            .HasConstraintName("fk_decisoes_do_conflito_do_inep_anterior").OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurarIndices(EntityTypeBuilder<DecisaoDoConflitoDoInep> builder)
    {
        builder.HasIndex(decisao => new { decisao.OcorrenciaId, decisao.OfertaCursoId }, "PrimeiraDecisao").IsUnique()
            .HasFilter("substitui_id IS NULL").HasDatabaseName("ux_decisoes_do_conflito_do_inep_primeira");
        builder.HasIndex(decisao => new { decisao.SubstituiId, decisao.OcorrenciaId, decisao.OfertaCursoId }).IsUnique().HasFilter("substitui_id IS NOT NULL")
            .HasDatabaseName("ux_decisoes_do_conflito_do_inep_substitui");
        builder.HasIndex(decisao => new { decisao.OcorrenciaId, decisao.OfertaCursoId }, "DecisoesPorOcorrenciaECurso")
            .HasDatabaseName("ix_decisoes_do_conflito_do_inep_ocorrencia_curso");
    }

    private static void ConfigurarIndicesDeApoio(EntityTypeBuilder<DecisaoDoConflitoDoInep> builder)
    {
        builder.HasIndex(decisao => new { decisao.LinhaDoConflitoId, decisao.OcorrenciaId })
            .HasDatabaseName("ix_decisoes_do_conflito_do_inep_linha_ocorrencia");
        builder.HasIndex(decisao => new { decisao.LinhaDoConflitoId, decisao.OfertaCursoId })
            .HasDatabaseName("ix_decisoes_do_conflito_do_inep_linha_curso");
    }
}
