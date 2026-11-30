namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

public sealed class LimitesDeEscolhasDoDadoConfiguration : IEntityTypeConfiguration<LimitesDeEscolhasDoDado>
{
    public void Configure(EntityTypeBuilder<LimitesDeEscolhasDoDado> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("limites_de_escolhas_do_dado", tabela =>
        {
            tabela.HasComment("Quantidades de escolhas declaradas para um dado do processo.");
            tabela.HasCheckConstraint("ck_limites_escolhas_minima", "quantidade_minima_de_escolhas >= 0");
            tabela.HasCheckConstraint("ck_limites_escolhas_maxima", "quantidade_maxima_de_escolhas >= 1");
            tabela.HasCheckConstraint("ck_limites_escolhas_intervalo", "quantidade_minima_de_escolhas <= quantidade_maxima_de_escolhas");
        });
        ConfigurarPropriedades(builder);
    }

    private static void ConfigurarPropriedades(EntityTypeBuilder<LimitesDeEscolhasDoDado> builder)
    {
        builder.HasKey(limites => limites.Id);
        builder.Property(limites => limites.Id).ValueGeneratedNever();
        builder.Property(limites => limites.ProcessoSeletivoId).HasComment("Identificador do processo seletivo.");
        builder.Property(limites => limites.CodigoDoDado).HasMaxLength(OpcaoDeclaradaFato.FatoCodigoMaxLength).IsRequired().HasComment("Código do dado do candidato.");
        builder.Property(limites => limites.QuantidadeMinimaDeEscolhas).HasComment("Quantidade mínima de escolhas, quando declarada.");
        builder.Property(limites => limites.QuantidadeMaximaDeEscolhas).HasComment("Quantidade máxima de escolhas, quando declarada.");
        builder.HasIndex(limites => new { limites.ProcessoSeletivoId, limites.CodigoDoDado }).IsUnique().HasDatabaseName("ux_limites_escolhas_processo_dado");
        builder.HasOne<ProcessoSeletivo>().WithMany().HasForeignKey(limites => limites.ProcessoSeletivoId).OnDelete(DeleteBehavior.Cascade);
    }
}
