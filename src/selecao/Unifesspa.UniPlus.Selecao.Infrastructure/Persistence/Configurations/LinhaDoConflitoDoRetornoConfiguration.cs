namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class LinhaDoConflitoDoRetornoConfiguration : IEntityTypeConfiguration<LinhaDoConflitoDoRetorno>
{
    public void Configure(EntityTypeBuilder<LinhaDoConflitoDoRetorno> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarPropriedades(builder);
        ConfigurarDescricoes(builder);
        ConfigurarVinculos(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<LinhaDoConflitoDoRetorno> builder)
    {
        builder.ToTable("linhas_do_conflito_do_retorno", tabela =>
        {
            tabela.HasComment("Linhas do arquivo de retorno do INEP em conflito, isto é, mais de uma linha para a mesma inscrição.");
            tabela.HasCheckConstraint("ck_linhas_do_conflito_do_retorno_numero", "numero_da_linha >= 1");
            tabela.HasCheckConstraint("ck_linhas_do_conflito_do_retorno_numero_enem", "numero_de_inscricao_no_enem ~ '^[0-9]{12}$'");
        });
        builder.HasKey(linha => linha.Id);
        builder.HasAlternateKey(linha => new { linha.Id, linha.OcorrenciaId }).HasName("uq_linhas_do_conflito_do_retorno_id_ocorrencia");
        builder.HasIndex(linha => new { linha.OcorrenciaId, linha.NumeroDaLinha }).IsUnique().HasDatabaseName("ux_linhas_do_conflito_do_retorno_ocorrencia_numero");
    }

    private static void ConfigurarPropriedades(EntityTypeBuilder<LinhaDoConflitoDoRetorno> builder)
    {
        builder.Property(linha => linha.Id).ValueGeneratedNever();
        builder.Property(linha => linha.NumeroDeInscricaoNoEnem).HasMaxLength(InscritoDoLoteDeNotas.DigitosDoNumeroDeInscricao)
            .IsRequired().ClassificaComo(ClassificacaoDeProtecao.Identificador);
    }

    private static void ConfigurarDescricoes(EntityTypeBuilder<LinhaDoConflitoDoRetorno> builder)
    {
        builder.Property(linha => linha.Id).HasComment("Identificador da linha em conflito.");
        builder.Property(linha => linha.OcorrenciaId).HasComment("Ocorrência de conflito da importação das notas do INEP à qual a linha pertence.");
        builder.Property(linha => linha.NumeroDaLinha).HasComment("Número da linha no arquivo de retorno do INEP, a partir de 1.");
        builder.Property(linha => linha.NumeroDeInscricaoNoEnem).HasComment("Número de inscrição no ENEM informado na linha.");
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<LinhaDoConflitoDoRetorno> builder)
    {
        builder.HasOne<OcorrenciaDoLoteDeNotas>().WithMany(ocorrencia => ocorrencia.LinhasDoConflito)
            .HasForeignKey(linha => linha.OcorrenciaId).HasConstraintName("fk_linhas_do_conflito_do_retorno_ocorrencia").OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(linha => linha.Notas).WithOne().HasForeignKey(nota => nota.LinhaDoConflitoId)
            .HasConstraintName("fk_notas_da_linha_do_conflito_linha").OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(linha => linha.Avaliacoes).WithOne()
            .HasForeignKey(avaliacao => new { avaliacao.LinhaDoConflitoId, avaliacao.OcorrenciaId })
            .HasPrincipalKey(linha => new { linha.Id, linha.OcorrenciaId })
            .HasConstraintName("fk_avaliacoes_do_conflito_linha_ocorrencia").OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(linha => linha.Notas).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(linha => linha.Avaliacoes).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
