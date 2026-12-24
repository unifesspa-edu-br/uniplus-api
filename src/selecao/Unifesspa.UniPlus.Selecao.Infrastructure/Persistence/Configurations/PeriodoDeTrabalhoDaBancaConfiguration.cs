namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class PeriodoDeTrabalhoDaBancaConfiguration : IEntityTypeConfiguration<PeriodoDeTrabalhoDaBanca>
{
    public void Configure(EntityTypeBuilder<PeriodoDeTrabalhoDaBanca> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("periodos_de_trabalho_da_banca", static tabela =>
        {
            tabela.HasComment("Períodos em que cada banca trabalha, informados pela unidade; dois da mesma banca não coincidem nem em parte.");
            tabela.HasCheckConstraint("ck_periodos_de_trabalho_da_banca_termino", "termina_em > inicia_em");
            tabela.HasCheckConstraint("ck_periodos_de_trabalho_da_banca_chamada", "numero_da_chamada >= 1");
        });
        builder.HasKey(periodo => periodo.Id);
        ConfigurarColunas(builder);
        builder.HasIndex(periodo => new { periodo.BancaId, periodo.NumeroDaChamada, periodo.IniciaEm })
            .HasDatabaseName("ix_periodos_de_trabalho_da_banca_banca_chamada");
    }

    private static void ConfigurarColunas(EntityTypeBuilder<PeriodoDeTrabalhoDaBanca> builder)
    {
        builder.Property(periodo => periodo.Id).ValueGeneratedNever().HasComment("Identificador do período.");
        builder.Property(periodo => periodo.BancaId).HasComment("Banca que trabalha no período.");
        builder.Property(periodo => periodo.NumeroDaChamada).HasComment("Chamada em que a banca trabalha no período, vazia em fase sem chamadas.");
        builder.Property(periodo => periodo.IniciaEm).HasComment("Início do período de trabalho.");
        builder.Property(periodo => periodo.TerminaEm).HasComment("Término do período de trabalho, que não entra nele.");
    }
}
