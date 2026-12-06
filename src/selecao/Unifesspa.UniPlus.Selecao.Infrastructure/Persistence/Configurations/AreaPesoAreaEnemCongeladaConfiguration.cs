namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

/// <summary>
/// Configuração EF Core de <see cref="AreaPesoAreaEnemCongelada"/> — uma área de um grupo
/// do quadro de pesos por área congelado na classificação.
/// </summary>
[SuppressMessage(
    "Performance",
    "CA1812:Avoid uninstantiated internal classes",
    Justification = "Instanciada via EF Core ModelBuilder.ApplyConfigurationsFromAssembly por reflection.")]
internal sealed class AreaPesoAreaEnemCongeladaConfiguration : IEntityTypeConfiguration<AreaPesoAreaEnemCongelada>
{
    public void Configure(EntityTypeBuilder<AreaPesoAreaEnemCongelada> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        builder.ToTable("areas_do_quadro_de_pesos", t =>
        {
            t.HasComment(
                "Peso e corte de cada área do ENEM num grupo do quadro de pesos por área, copiado da resolução quando a classificação é definida e substituído quando ela muda.");

            // As mesmas faixas da tabela de origem, no cadastro de Pesos por Área: gravação que
            // não passe pelo agregado não deixa peso negativo nem corte fora da nota do ENEM.
            t.HasCheckConstraint("ck_areas_do_quadro_de_pesos_peso", "peso >= 0");
            t.HasCheckConstraint(
                "ck_areas_do_quadro_de_pesos_corte",
                $"corte IS NULL OR (corte >= 0 AND corte <= {TamanhosMaximosDoPesoPorAreaDoEnem.CorteMaximo.ToString(CultureInfo.InvariantCulture)})");
        });
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id)
            .ValueGeneratedNever()
            .HasComment("Identificador interno (UUIDv7) da área do quadro de pesos.");

        builder.Property(a => a.GrupoPesoAreaEnemCongeladoId)
            .HasColumnName("grupo_do_quadro_de_pesos_id")
            .HasComment("Identificador do grupo do quadro de pesos ao qual a área pertence.");


        builder.Property(a => a.Codigo)
            .HasMaxLength(LimitesDoEnvelope.AreaPesoAreaEnemCodigo)
            .IsRequired()
            .HasComment("Código da área do ENEM, sem abreviação e sem acento, copiado da resolução de Pesos por Área.");
        builder.Property(a => a.Rotulo)
            .HasMaxLength(LimitesDoEnvelope.AreaPesoAreaEnemRotulo)
            .IsRequired()
            .HasComment("Rótulo oficial da área do ENEM, copiado junto do código.");
        builder.Property(a => a.Peso)
            .HasPrecision(TamanhosMaximosDoPesoPorAreaDoEnem.DigitosDoPeso, TamanhosMaximosDoPesoPorAreaDoEnem.CasasDoPeso)
            .IsRequired()
            .HasComment("Peso da área na média do grupo, copiado da resolução de Pesos por Área.");
        builder.Property(a => a.Corte)
            .HasPrecision(TamanhosMaximosDoPesoPorAreaDoEnem.DigitosDoCorte, TamanhosMaximosDoPesoPorAreaDoEnem.CasasDoCorte)
            .HasComment("Nota mínima da área (0 a 1000), copiada da resolução de Pesos por Área; nulo quando a área não tem corte.");

        builder.HasIndex(a => new { a.GrupoPesoAreaEnemCongeladoId, a.Codigo })
            .IsUnique()
            .HasDatabaseName("ux_areas_do_quadro_de_pesos_grupo_do_quadro_codigo");
    }
}
