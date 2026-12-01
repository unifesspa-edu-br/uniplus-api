namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812:Avoid uninstantiated internal classes",
    Justification = "Instanciada via EF Core ModelBuilder.ApplyConfigurationsFromAssembly por reflection.")]
internal sealed class AceiteDaInscricaoRecordConfiguration : IEntityTypeConfiguration<AceiteDaInscricaoRecord>
{
    public void Configure(EntityTypeBuilder<AceiteDaInscricaoRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        builder.ToTable("aceites_da_inscricao", t => t.HasComment("O aceite de um termo na inscrição, com a versão e o hash da versão fixada."));

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.PreenchimentoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Identificador do preenchimento ao qual pertence.");
        builder.HasOne<PreenchimentoDoFormularioRecord>().WithMany().HasForeignKey(a => a.PreenchimentoId)
            .HasConstraintName("fk_aceites_da_inscricao_preenchimentos_do_formulario").OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(a => a.PreenchimentoId).HasDatabaseName("ix_aceites_da_inscricao_preenchimento");
        builder.Property(a => a.TermoCodigo).IsRequired();
        builder.Property(a => a.HashVersao).IsRequired();

        builder.HasOne<InscricaoRecord>()
            .WithMany()
            .HasForeignKey(a => a.InscricaoId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(a => new { a.PreenchimentoId, a.Ordem })
            .IsUnique()
            .HasDatabaseName("ux_aceites_da_inscricao_ordem");
    }
}
