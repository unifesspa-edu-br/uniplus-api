namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>Configuração EF Core das inscrições nas partes do envio ao INEP.</summary>
public sealed class InscricaoNaParteDoEnvioConfiguration : IEntityTypeConfiguration<InscricaoNaParteDoEnvio>
{
    public void Configure(EntityTypeBuilder<InscricaoNaParteDoEnvio> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("inscricoes_na_parte_do_envio", tabela =>
        {
            tabela.HasComment("Inscrições e respectivas partes de uma geração de envio ao INEP.");
            tabela.HasCheckConstraint("ck_inscricoes_na_parte_do_envio_numero", "numero_da_parte >= 1");
        });
        builder.HasKey(i => new { i.GeracaoDeEnvioId, i.InscricaoId }).HasName("pk_inscricoes_na_parte_do_envio");
        builder.Property(i => i.GeracaoDeEnvioId).IsRequired().HasComment("Identificador da geração do envio.");
        builder.Property(i => i.InscricaoId).IsRequired().HasComment("Identificador da inscrição enviada.");
        builder.Property(i => i.NumeroDaParte).IsRequired().HasComment("Número da parte em que a inscrição foi enviada.");
        builder.HasIndex(i => new { i.GeracaoDeEnvioId, i.NumeroDaParte }).HasDatabaseName("ix_inscricoes_na_parte_do_envio_parte");
        builder.HasOne<InscricaoRecord>().WithMany().HasForeignKey(i => i.InscricaoId)
            .HasConstraintName("fk_inscricoes_na_parte_do_envio_inscricao").OnDelete(DeleteBehavior.Restrict);
    }
}
