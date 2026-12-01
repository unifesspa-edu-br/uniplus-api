namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812:Avoid uninstantiated internal classes",
    Justification = "Instanciada via EF Core ModelBuilder.ApplyConfigurationsFromAssembly por reflection.")]
internal sealed class OcorrenciaDeGrupoDaInscricaoRecordConfiguration : IEntityTypeConfiguration<OcorrenciaDeGrupoDaInscricaoRecord>
{
    public void Configure(EntityTypeBuilder<OcorrenciaDeGrupoDaInscricaoRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        builder.Property(o => o.PreenchimentoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Identificador do preenchimento ao qual pertence.");
        builder.HasOne<PreenchimentoDoFormularioRecord>().WithMany().HasForeignKey(o => o.PreenchimentoId)
            .HasConstraintName("fk_grupos_da_inscricao_preenchimentos_do_formulario").OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(o => o.PreenchimentoId).HasDatabaseName("ix_grupos_da_inscricao_preenchimento");

        builder.ToTable("grupos_da_inscricao", t => t.HasComment(
            "Uma ocorrência de grupo repetível da inscrição, como cada dependente de um grupo de dependentes."));

        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();

        builder.Property(o => o.GrupoCodigo).HasMaxLength(FormaDoGrupo.CodigoMaxLength).IsRequired();
        builder.Property(o => o.MembroId)
            .IsRequired()
            .HasComment("O id estável que o formulário dá ao membro — reordenar a lista não troca a identidade dele.");

        builder.HasOne<InscricaoRecord>()
            .WithMany()
            .HasForeignKey(o => o.InscricaoId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasAlternateKey(o => new { o.InscricaoId, o.GrupoCodigo, o.MembroId })
            .HasName("ux_grupos_da_inscricao_membro");
    }
}
