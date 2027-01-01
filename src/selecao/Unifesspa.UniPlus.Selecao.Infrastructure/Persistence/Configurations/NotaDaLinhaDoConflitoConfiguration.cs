namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using System.Globalization;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class NotaDaLinhaDoConflitoConfiguration : IEntityTypeConfiguration<NotaDaLinhaDoConflito>
{
    public void Configure(EntityTypeBuilder<NotaDaLinhaDoConflito> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarPropriedades(builder);
        ConfigurarDescricoes(builder);
        ConfigurarVinculos(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<NotaDaLinhaDoConflito> builder)
    {
        builder.ToTable("notas_da_linha_do_conflito", tabela =>
        {
            tabela.HasComment("Nota e situação de cada uma das cinco áreas do ENEM em cada linha em conflito.");
            tabela.HasCheckConstraint("ck_notas_da_linha_do_conflito_nota", $"nota BETWEEN 0 AND {EscalaDaNotaDoEnem.Maxima.ToString(CultureInfo.InvariantCulture)}");
            tabela.HasCheckConstraint("ck_notas_da_linha_do_conflito_situacao", $"situacao IN ({SqlDosCodigosDeContrato.Lista<SituacaoDaProvaNoEnem>()})");
        });
        builder.HasKey(nota => nota.Id);
        builder.HasIndex(nota => new { nota.LinhaDoConflitoId, nota.AreaCodigo }).IsUnique().HasDatabaseName("ux_notas_da_linha_do_conflito_linha_area");
    }

    private static void ConfigurarPropriedades(EntityTypeBuilder<NotaDaLinhaDoConflito> builder)
    {
        builder.Property(nota => nota.Id).ValueGeneratedNever();
        builder.Property(nota => nota.AreaCodigo).HasMaxLength(40).IsRequired();
        builder.Property(nota => nota.Nota).HasPrecision(LancamentoDeNotaConfiguration.PrecisaoDaNota, LancamentoDeNotaConfiguration.EscalaDaNota).IsRequired();
        builder.Property(nota => nota.Situacao).HasMaxLength(8).IsRequired();
    }

    private static void ConfigurarDescricoes(EntityTypeBuilder<NotaDaLinhaDoConflito> builder)
    {
        builder.Property(nota => nota.Id).HasComment("Identificador da nota.");
        builder.Property(nota => nota.LinhaDoConflitoId).HasComment("Linha em conflito à qual a nota pertence.");
        builder.Property(nota => nota.AreaCodigo).HasComment("Código da área do ENEM: REDACAO, CIENCIAS_DA_NATUREZA, CIENCIAS_HUMANAS, LINGUAGENS ou MATEMATICA.");
        builder.Property(nota => nota.Nota).HasComment("Nota da área do ENEM, de 0 a 1000 pontos, que vem zerada quando o candidato faltou à prova.");
        builder.Property(nota => nota.Situacao).HasComment("Situação do candidato na prova da área: PRESENTE se fez a prova, AUSENTE se faltou.");
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<NotaDaLinhaDoConflito> builder)
    {
        builder.HasOne<LinhaDoConflitoDoRetorno>().WithMany(linha => linha.Notas)
            .HasForeignKey(nota => nota.LinhaDoConflitoId).HasConstraintName("fk_notas_da_linha_do_conflito_linha").OnDelete(DeleteBehavior.Restrict);
    }
}
