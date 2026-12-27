namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Converters;

public sealed class PrazoDaManifestacaoDeInteresseConfiguration : IEntityTypeConfiguration<PrazoDaManifestacaoDeInteresse>
{
    public void Configure(EntityTypeBuilder<PrazoDaManifestacaoDeInteresse> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarChamadaEPeriodo(builder);
        ConfigurarAutoria(builder);
        ConfigurarVinculos(builder);
        ConfigurarEncadeamento(builder);
        ConfigurarIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<PrazoDaManifestacaoDeInteresse> builder)
    {
        builder.ToTable("prazos_manifestacao_interesse", tabela =>
        {
            tabela.HasComment("Prazos em que a pessoa confirma o interesse nas vagas remanescentes, por chamada do processo seletivo. Uma linha nunca muda nem é apagada: a alteração do prazo grava outra linha.");
            tabela.HasCheckConstraint("ck_prazos_manifestacao_interesse_chamada", "numero_da_chamada >= 1");
            tabela.HasCheckConstraint("ck_prazos_manifestacao_interesse_periodo", "fim > inicio");
            tabela.HasCheckConstraint("ck_prazos_manifestacao_interesse_substitui", "substitui_id <> id");
        });
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever().HasComment("Identificador do prazo.");
    }

    private static void ConfigurarChamadaEPeriodo(EntityTypeBuilder<PrazoDaManifestacaoDeInteresse> builder)
    {
        builder.Property(p => p.ProcessoSeletivoId).HasComment("Processo seletivo da chamada.");
        builder.Property(p => p.VersaoConfiguracaoId)
            .HasComment("Versão da configuração do processo que valia quando a chamada teve o primeiro prazo. A alteração do prazo conserva a mesma versão.");
        builder.Property(p => p.FaseChave).HasConversion<ChaveLocalValueConverter>().HasMaxLength(ChaveLocal.ComprimentoMaximo)
            .IsRequired()
            .HasComment("Nome-chave da fase organizada em chamadas cuja unidade responsável altera e consulta o prazo. A alteração do prazo conserva a mesma fase.");
        builder.Property(p => p.NumeroDaChamada).HasConversion<NumeroDaChamadaValueConverter>()
            .HasComment("Número da chamada que recebe as confirmações, a partir de 1.");
        builder.Property(p => p.Inicio).HasComment("Data e hora em que o prazo começa. A confirmação feita nesse instante já vale.");
        builder.Property(p => p.Fim).HasComment("Data e hora em que o prazo termina. A confirmação feita nesse instante ainda vale.");
        builder.Ignore(p => p.Periodo);
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<PrazoDaManifestacaoDeInteresse> builder)
    {
        builder.Property(p => p.DefinidoPor).HasColumnName("definido_por_conta").HasMaxLength(255)
            .IsRequired().ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Conta de quem definiu ou alterou o prazo.");
        builder.Property(p => p.DefinidoEm).HasComment("Data e hora em que o prazo foi registrado.");
        builder.Property(p => p.SubstituiId).HasComment("Prazo anterior da mesma chamada que este substitui. Vazio no primeiro prazo da chamada.");
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<PrazoDaManifestacaoDeInteresse> builder)
    {
        builder.HasOne<ProcessoSeletivo>().WithMany().HasForeignKey(p => p.ProcessoSeletivoId)
            .HasConstraintName("fk_prazos_manifestacao_interesse_processo").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<VersaoConfiguracao>().WithMany().HasForeignKey(p => new { p.VersaoConfiguracaoId, p.ProcessoSeletivoId })
            .HasPrincipalKey(v => new { v.Id, v.ProcessoSeletivoId })
            .HasConstraintName("fk_prazos_manifestacao_interesse_versao").OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurarEncadeamento(EntityTypeBuilder<PrazoDaManifestacaoDeInteresse> builder)
    {
        builder.HasAlternateKey(p => new { p.Id, p.ProcessoSeletivoId, p.NumeroDaChamada })
            .HasName("uq_prazos_manifestacao_interesse_chamada");
        builder.HasOne<PrazoDaManifestacaoDeInteresse>().WithMany()
            .HasForeignKey(p => new { p.SubstituiId, p.ProcessoSeletivoId, p.NumeroDaChamada })
            .HasPrincipalKey(p => new { p.Id, p.ProcessoSeletivoId, p.NumeroDaChamada })
            .HasConstraintName("fk_prazos_manifestacao_interesse_anterior").OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurarIndices(EntityTypeBuilder<PrazoDaManifestacaoDeInteresse> builder)
    {
        builder.HasIndex(p => new { p.ProcessoSeletivoId, p.NumeroDaChamada }, "PrimeiroPrazo").IsUnique()
            .HasFilter("substitui_id IS NULL").HasDatabaseName("ux_prazos_manifestacao_interesse_primeiro");
        builder.HasIndex(p => new { p.SubstituiId, p.ProcessoSeletivoId, p.NumeroDaChamada }).IsUnique()
            .HasFilter("substitui_id IS NOT NULL").HasDatabaseName("ux_prazos_manifestacao_interesse_substitui");
        builder.HasIndex(p => new { p.ProcessoSeletivoId, p.NumeroDaChamada }, "PrazosDaChamada")
            .HasDatabaseName("ix_prazos_manifestacao_interesse_processo_chamada");
        builder.HasIndex(p => new { p.VersaoConfiguracaoId, p.ProcessoSeletivoId })
            .HasDatabaseName("ix_prazos_manifestacao_interesse_versao_processo");
    }
}
