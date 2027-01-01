namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using System.Globalization;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AvaliacaoDoConflitoConfiguration : IEntityTypeConfiguration<AvaliacaoDoConflito>
{
    public void Configure(EntityTypeBuilder<AvaliacaoDoConflito> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarPropriedades(builder);
        ConfigurarDescricoes(builder);
        ConfigurarVinculos(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<AvaliacaoDoConflito> builder)
    {
        builder.ToTable("avaliacoes_do_conflito", tabela =>
        {
            tabela.HasComment("Média ponderada de cada linha em conflito, apurada para cada oferta de curso da inscrição.");
            tabela.HasCheckConstraint("ck_avaliacoes_do_conflito_somas",
                $"soma_dos_pesos > 0 AND soma_ponderada >= 0 AND soma_ponderada <= soma_dos_pesos * {EscalaDaNotaDoEnem.Maxima.ToString(CultureInfo.InvariantCulture)}");
        });
        builder.HasKey(avaliacao => avaliacao.Id);
        builder.HasAlternateKey(avaliacao => new { avaliacao.LinhaDoConflitoId, avaliacao.OfertaCursoId })
            .HasName("uq_avaliacoes_do_conflito_linha_curso");
    }

    private static void ConfigurarPropriedades(EntityTypeBuilder<AvaliacaoDoConflito> builder)
    {
        builder.Property(avaliacao => avaliacao.Id).ValueGeneratedNever();
        builder.Property(avaliacao => avaliacao.GrupoAreaEnemCodigo).HasMaxLength(GrupoAreaEnemSnapshot.CodigoMaxLength).IsRequired();
        builder.Property(avaliacao => avaliacao.SomaPonderada).HasColumnType("numeric");
        builder.Property(avaliacao => avaliacao.SomaDosPesos).HasColumnType("numeric");
    }

    private static void ConfigurarDescricoes(EntityTypeBuilder<AvaliacaoDoConflito> builder)
    {
        builder.Property(avaliacao => avaliacao.Id).HasComment("Identificador da avaliação.");
        builder.Property(avaliacao => avaliacao.LinhaDoConflitoId).HasComment("Linha em conflito avaliada.");
        builder.Property(avaliacao => avaliacao.OcorrenciaId).HasComment("Ocorrência de conflito da importação das notas do INEP à qual a linha pertence.");
        builder.Property(avaliacao => avaliacao.OfertaCursoId).HasComment("Oferta de curso para a qual a linha foi avaliada.");
        builder.Property(avaliacao => avaliacao.GrupoAreaEnemCodigo).HasComment("Código do grupo de área do curso no edital divulgado, que define os pesos das áreas do ENEM na média.");
        builder.Property(avaliacao => avaliacao.SomaPonderada).HasComment("Soma das notas das cinco áreas do ENEM, cada uma multiplicada pelo peso da área no grupo de área do curso.");
        builder.Property(avaliacao => avaliacao.SomaDosPesos).HasComment("Soma dos pesos das cinco áreas do ENEM no grupo de área do curso, usada para dividir a soma ponderada e obter a média.");
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<AvaliacaoDoConflito> builder)
    {
        builder.HasOne<LinhaDoConflitoDoRetorno>().WithMany(linha => linha.Avaliacoes)
            .HasForeignKey(avaliacao => new { avaliacao.LinhaDoConflitoId, avaliacao.OcorrenciaId })
            .HasPrincipalKey(linha => new { linha.Id, linha.OcorrenciaId })
            .HasConstraintName("fk_avaliacoes_do_conflito_linha_ocorrencia").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(avaliacao => new { avaliacao.LinhaDoConflitoId, avaliacao.OcorrenciaId })
            .HasDatabaseName("ix_avaliacoes_do_conflito_linha_ocorrencia");
    }
}
