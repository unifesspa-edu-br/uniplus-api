namespace Unifesspa.UniPlus.Ingresso.Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Domain.Enums;
using Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

public sealed class ChamadaConfiguration : IEntityTypeConfiguration<Chamada>
{
    private const int CodigoDeContratoMaxLength = 30;
    private const int IdentificadorDaContaMaxLength = 255;
    private const string IndiceDoNumero = "ux_chamadas_processo_fase_numero";

    public void Configure(EntityTypeBuilder<Chamada> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        ConfigurarTabela(builder);
        builder.HasKey(c => c.Id);
        ConfigurarOrigem(builder);
        ConfigurarSituacao(builder);
        ConfigurarPeriodoDeEnvio(builder);
        ConfigurarAutoria(builder);
        builder.HasMany(c => c.Convocacoes).WithOne().HasForeignKey(cv => cv.ChamadaId);
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<Chamada> builder)
    {
        builder.Property(c => c.CreatedBy).HasMaxLength(IdentificadorDaContaMaxLength);
        builder.Property(c => c.UpdatedBy).HasMaxLength(IdentificadorDaContaMaxLength);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<Chamada> builder) =>
        builder.ToTable("chamadas", static tabela =>
        {
            tabela.HasComment("Chamadas de uma fase do processo seletivo.");
            tabela.HasCheckConstraint("ck_chamadas_status", $"status IN ({SqlDosCodigosDeContrato.Lista<StatusChamada>()})");
            tabela.HasCheckConstraint("ck_chamadas_periodo_de_envio", "fim_do_envio > inicio_do_envio");
        });

    // O índice não filtra chamada excluída: o número de uma chamada publicada não se reaproveita.
    private static void ConfigurarOrigem(EntityTypeBuilder<Chamada> builder)
    {
        builder.Property(c => c.ProcessoSeletivoId).HasComment("Identificador do processo seletivo.");
        builder.Property(c => c.FaseChave).HasConversion<ChaveLocalValueConverter>().HasMaxLength(ChaveLocal.ComprimentoMaximo)
            .HasComment("Nome-chave da fase do processo que se organiza em chamadas.").IsRequired();
        builder.Property(c => c.VersaoConfiguracaoId).HasComment("Identificador da versão do edital que a chamada segue.");
        builder.Property(c => c.AtoDaClassificacaoId)
            .HasComment("Identificador do ato do resultado de onde a lista de convocados saiu.");
        builder.Property(c => c.Numero).IsRequired();
        builder.HasIndex(c => new { c.ProcessoSeletivoId, c.FaseChave, c.Numero }).IsUnique().HasDatabaseName(IndiceDoNumero);
    }

    private static void ConfigurarSituacao(EntityTypeBuilder<Chamada> builder)
    {
        builder.Property(c => c.Status)
            .HasMaxLength(CodigoDeContratoMaxLength)
            .HasComment("Situação da chamada.")
            .IsRequired();
        builder.Property(c => c.DataPublicacao).IsRequired();
    }

    private static void ConfigurarPeriodoDeEnvio(EntityTypeBuilder<Chamada> builder)
    {
        builder.OwnsOne(c => c.PeriodoDeEnvio, ConfigurarColunasDoPeriodo);
        builder.Navigation(c => c.PeriodoDeEnvio).IsRequired();
    }

    private static void ConfigurarColunasDoPeriodo(OwnedNavigationBuilder<Chamada, PeriodoDeEnvio> periodo)
    {
        periodo.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        periodo.Property(p => p.Inicio).HasColumnName("inicio_do_envio").HasComment("Instante em que o envio da chamada começa.");
        periodo.Property(p => p.Fim).HasColumnName("fim_do_envio").HasComment("Instante em que o envio da chamada termina.");
    }
}
