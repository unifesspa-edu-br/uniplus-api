namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class AnaliseDaPortariaConfiguration : IEntityTypeConfiguration<AnaliseDaPortaria>
{
    public void Configure(EntityTypeBuilder<AnaliseDaPortaria> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("analises_da_portaria", tabela => tabela.HasComment("Análises a que cada portaria se aplica."));
        builder.HasKey(analise => new { analise.PortariaId, analise.AnaliseId });
        builder.Property(analise => analise.PortariaId).HasComment("Portaria que se aplica à análise.");
        builder.Property(analise => analise.ProcessoSeletivoId).HasComment("Processo seletivo da portaria.");
        builder.Property(analise => analise.AnaliseId).HasColumnName("banca_id").HasComment("Banca do edital que representa a análise.");
        builder.HasIndex(analise => new { analise.AnaliseId, analise.ProcessoSeletivoId }).HasDatabaseName("ix_analises_da_portaria_banca");
        builder.HasOne<IdentidadeDaBanca>().WithMany()
            .HasForeignKey(analise => new { analise.AnaliseId, analise.ProcessoSeletivoId })
            .HasPrincipalKey(banca => new { banca.Id, banca.ProcessoSeletivoId })
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_analises_da_portaria_banca");
    }
}
