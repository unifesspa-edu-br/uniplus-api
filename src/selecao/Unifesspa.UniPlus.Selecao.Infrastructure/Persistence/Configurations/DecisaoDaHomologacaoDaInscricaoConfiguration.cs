namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class DecisaoDaHomologacaoDaInscricaoConfiguration : IEntityTypeConfiguration<DecisaoDaHomologacaoDaInscricao>
{
    public void Configure(EntityTypeBuilder<DecisaoDaHomologacaoDaInscricao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarIdentidadeEOcorrencia(builder);
        ConfigurarDecisaoEMotivo(builder);
        ConfigurarAutoria(builder);
        ConfigurarVinculosDoProcesso(builder);
        ConfigurarVinculosDaInscricao(builder);
        ConfigurarEncadeamento(builder);
        ConfigurarIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<DecisaoDaHomologacaoDaInscricao> builder)
    {
        builder.ToTable("decisoes_da_homologacao", tabela =>
        {
            tabela.HasComment("Decisões da banca sobre a homologação das inscrições.");
            tabela.HasCheckConstraint("ck_decisoes_da_homologacao_substitui", "substitui_id <> id");
            tabela.HasCheckConstraint("ck_decisoes_da_homologacao_texto",
                $"resultado <> {SqlDosCodigosDeContrato.Literal(ResultadoDaDecisaoDaHomologacao.Deferida)} OR texto_complementar_cifrado IS NULL");
            tabela.HasCheckConstraint("ck_decisoes_da_homologacao_cifra", RestricaoDoTextoCifrado.Tamanho("texto_complementar_cifrado"));
            tabela.HasCheckConstraint("ck_decisoes_da_homologacao_ciclo", "ciclo_do_item >= 1");
            tabela.HasCheckConstraint("ck_decisoes_da_homologacao_resultado",
                $"resultado IN ({SqlDosCodigosDeContrato.Lista<ResultadoDaDecisaoDaHomologacao>()})");
        });
    }

    private static void ConfigurarIdentidadeEOcorrencia(EntityTypeBuilder<DecisaoDaHomologacaoDaInscricao> builder)
    {
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever().HasComment("Identificador da decisão.");
        builder.Property(d => d.ProcessoSeletivoId).HasComment("Processo seletivo da decisão.");
        builder.Property(d => d.VersaoConfiguracaoId).HasComment("Versão da configuração em que a decisão foi tomada.");
        builder.Property(d => d.BancaId).HasComment("Banca que tomou a decisão.");
        builder.Property(d => d.InscricaoId).HasComment("Inscrição avaliada.");
        builder.Property(d => d.ItemDoEdital).HasMaxLength(IdentidadeDoItemDoEdital.ChaveMaxLength)
            .IsRequired().HasComment("Chave do item do edital.");
        builder.Property(d => d.CicloDoItem).HasComment("Ciclo do item do edital.");
    }

    private static void ConfigurarDecisaoEMotivo(EntityTypeBuilder<DecisaoDaHomologacaoDaInscricao> builder)
    {
        builder.Property(d => d.Resultado).HasMaxLength(10).HasComment("Resultado da decisão.");
        builder.Property(d => d.MotivoId).HasComment("Motivo do cadastro escolhido na decisão.");
        builder.Property(d => d.TextoComplementar).HasColumnName("texto_complementar_cifrado")
            .HasConversion(v => v!.ParaBytes(), v => TextoSensivelCifrado.Reidratar(v))
            .HasColumnType("bytea").ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Texto complementar guardado de forma protegida.");
        builder.Property(d => d.SubstituiId).HasComment("Decisão anterior substituída.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<DecisaoDaHomologacaoDaInscricao> builder)
    {
        builder.Property(d => d.DecididoPor).HasColumnName("decidido_por_conta").HasMaxLength(255)
            .IsRequired().ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Conta de quem decidiu.");
        builder.Property(d => d.DecididoPorNome).HasMaxLength(255)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Nome de quem decidiu no momento da decisão.");
        builder.Property(d => d.DecididoEm).HasComment("Instante da decisão.");
    }

    private static void ConfigurarVinculosDoProcesso(EntityTypeBuilder<DecisaoDaHomologacaoDaInscricao> builder)
    {
        builder.HasOne<ProcessoSeletivo>().WithMany().HasForeignKey(d => d.ProcessoSeletivoId)
            .HasConstraintName("fk_decisoes_da_homologacao_processo").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<VersaoConfiguracao>().WithMany().HasForeignKey(d => new { d.VersaoConfiguracaoId, d.ProcessoSeletivoId })
            .HasPrincipalKey(v => new { v.Id, v.ProcessoSeletivoId })
            .HasConstraintName("fk_decisoes_da_homologacao_versao").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<IdentidadeDaBanca>().WithMany().HasForeignKey(d => new { d.BancaId, d.ProcessoSeletivoId })
            .HasPrincipalKey(b => new { b.Id, b.ProcessoSeletivoId })
            .HasConstraintName("fk_decisoes_da_homologacao_banca").OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurarVinculosDaInscricao(EntityTypeBuilder<DecisaoDaHomologacaoDaInscricao> builder)
    {
        builder.HasOne<InscricaoRecord>().WithMany().HasForeignKey(d => d.InscricaoId)
            .HasConstraintName("fk_decisoes_da_homologacao_inscricao").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MotivoDeDecisao>().WithMany().HasForeignKey(d => d.MotivoId)
            .HasConstraintName("fk_decisoes_da_homologacao_motivo").OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurarEncadeamento(EntityTypeBuilder<DecisaoDaHomologacaoDaInscricao> builder)
    {
        builder.HasAlternateKey(d => new { d.Id, d.InscricaoId, d.ItemDoEdital, d.CicloDoItem })
            .HasName("uq_decisoes_da_homologacao_ocorrencia");
        builder.HasOne<DecisaoDaHomologacaoDaInscricao>().WithMany()
            .HasForeignKey(d => new { d.SubstituiId, d.InscricaoId, d.ItemDoEdital, d.CicloDoItem })
            .HasPrincipalKey(d => new { d.Id, d.InscricaoId, d.ItemDoEdital, d.CicloDoItem })
            .HasConstraintName("fk_decisoes_da_homologacao_anterior").OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurarIndices(EntityTypeBuilder<DecisaoDaHomologacaoDaInscricao> builder)
    {
        builder.HasIndex(d => new { d.InscricaoId, d.ItemDoEdital, d.CicloDoItem }).IsUnique()
            .HasFilter("substitui_id IS NULL").HasDatabaseName("ux_decisoes_da_homologacao_primeira");
        builder.HasIndex(d => d.SubstituiId).IsUnique().HasFilter("substitui_id IS NOT NULL")
            .HasDatabaseName("ux_decisoes_da_homologacao_substitui");
        builder.HasIndex(d => new { d.ProcessoSeletivoId, d.ItemDoEdital, d.CicloDoItem })
            .HasDatabaseName("ix_decisoes_da_homologacao_processo_item_ciclo");
        builder.HasIndex(d => new { d.SubstituiId, d.InscricaoId, d.ItemDoEdital, d.CicloDoItem })
            .HasDatabaseName("ix_decisoes_da_homologacao_substitui_inscricao_item");
        builder.HasIndex(d => new { d.VersaoConfiguracaoId, d.ProcessoSeletivoId })
            .HasDatabaseName("ix_decisoes_da_homologacao_versao_processo");
    }
}
