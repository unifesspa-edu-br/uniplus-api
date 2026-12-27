namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Converters;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class ManifestacaoDeInteresseRecebidaConfiguration : IEntityTypeConfiguration<ManifestacaoDeInteresseRecebida>
{
    // Uma só confirmação por inscrição e chamada. A aplicação reconhece a gravação repetida por este nome, escrito lá também.
    private const string IndiceDaConfirmacaoUnica = "ux_manifestacoes_de_interesse_inscricao_chamada";

    public void Configure(EntityTypeBuilder<ManifestacaoDeInteresseRecebida> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarConfirmacao(builder);
        ConfigurarVinculos(builder);
        ConfigurarIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<ManifestacaoDeInteresseRecebida> builder)
    {
        builder.ToTable("manifestacoes_de_interesse", tabela =>
        {
            tabela.HasComment("Confirmações de interesse nas vagas remanescentes, no máximo uma por inscrição em cada chamada. Uma linha nunca muda nem é apagada.");
            tabela.HasCheckConstraint("ck_manifestacoes_de_interesse_chamada", "numero_da_chamada >= 1");
        });
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever().HasComment("Identificador da confirmação, mostrado no comprovante.");
    }

    private static void ConfigurarConfirmacao(EntityTypeBuilder<ManifestacaoDeInteresseRecebida> builder)
    {
        builder.Property(m => m.ProcessoSeletivoId).HasComment("Processo seletivo da inscrição.");
        builder.Property(m => m.InscricaoId).HasComment("Inscrição que confirmou o interesse.");
        builder.Property(m => m.PrazoId).HasComment("Prazo que valia no instante da confirmação.");
        builder.Property(m => m.NumeroDaChamada).HasConversion<NumeroDaChamadaValueConverter>()
            .HasComment("Número da chamada em que o interesse foi confirmado, a partir de 1.");
        builder.Property(m => m.ConfirmadaPor).HasColumnName("confirmada_por_conta").HasMaxLength(255)
            .IsRequired().ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Conta que confirmou o interesse.");
        builder.Property(m => m.ConfirmadaEm).HasComment("Data e hora em que o sistema recebeu a confirmação.");
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<ManifestacaoDeInteresseRecebida> builder)
    {
        builder.HasOne<ProcessoSeletivo>().WithMany().HasForeignKey(m => m.ProcessoSeletivoId)
            .HasConstraintName("fk_manifestacoes_de_interesse_processo").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InscricaoRecord>().WithMany().HasForeignKey(m => m.InscricaoId)
            .HasConstraintName("fk_manifestacoes_de_interesse_inscricao").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PrazoDaManifestacaoDeInteresse>().WithMany()
            .HasForeignKey(m => new { m.PrazoId, m.ProcessoSeletivoId, m.NumeroDaChamada })
            .HasPrincipalKey(p => new { p.Id, p.ProcessoSeletivoId, p.NumeroDaChamada })
            .HasConstraintName("fk_manifestacoes_de_interesse_prazo").OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurarIndices(EntityTypeBuilder<ManifestacaoDeInteresseRecebida> builder)
    {
        builder.HasIndex(m => new { m.InscricaoId, m.NumeroDaChamada }).IsUnique().HasDatabaseName(IndiceDaConfirmacaoUnica);
        builder.HasIndex(m => new { m.ProcessoSeletivoId, m.NumeroDaChamada, m.Id })
            .HasDatabaseName("ix_manifestacoes_de_interesse_processo_chamada");
        builder.HasIndex(m => new { m.PrazoId, m.ProcessoSeletivoId, m.NumeroDaChamada })
            .HasDatabaseName("ix_manifestacoes_de_interesse_prazo");
    }
}
