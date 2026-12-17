namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Configuração dos registros de recebimento de retornos por parte.</summary>
public sealed class RecebimentoDeParteDoEnvioConfiguration : IEntityTypeConfiguration<RecebimentoDeParteDoEnvio>
{
    public void Configure(EntityTypeBuilder<RecebimentoDeParteDoEnvio> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("recebimentos_de_parte_do_envio", tabela =>
        {
            tabela.HasComment("Registros acrescentados para os retornos recebidos de cada parte do envio ao INEP.");
            tabela.HasCheckConstraint("ck_recebimentos_de_parte_do_envio_numero", "numero_da_parte >= 1");
        });
        ConfigurarColunas(builder);
        ConfigurarRelacionamentos(builder);
    }

    private static void ConfigurarColunas(EntityTypeBuilder<RecebimentoDeParteDoEnvio> builder)
    {
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever().HasComment("Identificador do recebimento.");
        builder.Property(r => r.GeracaoDeEnvioId).IsRequired().HasComment("Identificador da geração do envio.");
        builder.Property(r => r.NumeroDaParte).IsRequired().HasComment("Número da parte do envio.");
        builder.Property(r => r.ImportacaoId).IsRequired().HasComment("Identificador da importação do retorno.");
        builder.Property(r => r.RecebidoPor).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(255).IsRequired().HasComment("Conta de quem recebeu o retorno.");
        builder.Property(r => r.RecebidoPorNome).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(255).HasComment("Nome de quem recebeu o retorno, no momento da ação.");
        builder.Property(r => r.RecebidoEm).IsRequired().HasComment("Data e hora do recebimento do retorno.");
    }

    private static void ConfigurarRelacionamentos(EntityTypeBuilder<RecebimentoDeParteDoEnvio> builder)
    {
        builder.HasOne<GeracaoDeEnvioAoInep>().WithMany().HasForeignKey(r => r.GeracaoDeEnvioId)
            .HasConstraintName("fk_recebimentos_de_parte_do_envio_geracao").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<LoteDeNotasDoEnem>().WithMany().HasForeignKey(r => r.ImportacaoId)
            .HasConstraintName("fk_recebimentos_de_parte_do_envio_importacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => new { r.GeracaoDeEnvioId, r.NumeroDaParte, r.ImportacaoId }).IsUnique()
            .HasDatabaseName("ux_recebimentos_de_parte_do_envio_envio_parte_importacao");
    }
}
