namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class TermoAssinadoDaBancaConfiguration : IEntityTypeConfiguration<TermoAssinadoDaBanca>
{
    public void Configure(EntityTypeBuilder<TermoAssinadoDaBanca> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarIdentificacaoEArquivo(builder);
        ConfigurarVerificacao(builder);
        ConfigurarRelacoesEIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<TermoAssinadoDaBanca> builder)
    {
        builder.ToTable("termos_assinados_da_banca", tabela =>
        {
            tabela.HasComment("Termo de confidencialidade assinado do integrante.");
            tabela.HasCheckConstraint("ck_termos_assinados_da_banca_situacao", "situacao IN ('PENDENTE', 'EM_VERIFICACAO', 'VERIFICADO', 'RECUSADO')");
            tabela.HasCheckConstraint("ck_termos_assinados_da_banca_tamanho", "tamanho_declarado_bytes > 0 AND (tamanho_bytes IS NULL OR tamanho_bytes > 0)");
            tabela.HasCheckConstraint("ck_termos_assinados_da_banca_verificado", "situacao <> 'VERIFICADO' OR (hash_sha256 IS NOT NULL AND tamanho_bytes IS NOT NULL AND verificado_em IS NOT NULL)");
            tabela.HasCheckConstraint("ck_termos_assinados_da_banca_recusado", "situacao <> 'RECUSADO' OR (motivo_da_recusa IS NOT NULL AND recusado_em IS NOT NULL)");
            tabela.HasCheckConstraint("ck_termos_assinados_da_banca_motivo",
                $"motivo_da_recusa IN ({SqlDosCodigosDeContrato.Lista(MotivosDeRecusaSemOriginal.Valores)})");
        });
    }

    private static void ConfigurarIdentificacaoEArquivo(EntityTypeBuilder<TermoAssinadoDaBanca> builder)
    {
        builder.HasKey(termo => termo.Id);
        builder.Property(termo => termo.Id).ValueGeneratedNever().HasComment("Identifica o registro do termo de confidencialidade de uma pessoa designada.");
        builder.Property(termo => termo.DesignacaoId).HasComment("Designação à qual pertence o termo.");
        builder.Property(termo => termo.Situacao).HasMaxLength(20).HasComment("Situação da verificação do termo.");
        builder.Property(termo => termo.TamanhoDeclaradoBytes).HasComment("Tamanho declarado no pedido de envio.");
        builder.Property(termo => termo.TamanhoBytes).HasComment("Tamanho informado pela verificação.");
        builder.Property(termo => termo.ETag).HasColumnName("etag").HasMaxLength(256).HasComment("Identificador da versão do objeto enviado.");
        builder.Property(termo => termo.HashSha256).HasMaxLength(64).HasComment("Resumo de integridade do conteúdo.");
    }

    private static void ConfigurarVerificacao(EntityTypeBuilder<TermoAssinadoDaBanca> builder)
    {
        builder.Property(termo => termo.EnviadoEm).HasComment("Data e hora da confirmação do envio.");
        builder.Property(termo => termo.VerificadoEm).HasComment("Data e hora da verificação.");
        builder.Property(termo => termo.RecusadoEm).HasComment("Momento em que o arquivo enviado foi recusado, quando houver.");
        builder.Property(termo => termo.MotivoDaRecusa).AdmiteSomente(MotivosDeRecusaSemOriginal.Valores)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(38)
            .HasComment("Razão informada ao recusar o termo enviado.");
        builder.Property(termo => termo.ExpiraEm).HasComment("Data e hora de expiração do envio pendente.");
        builder.Property(termo => termo.Publicacoes).HasComment("Número de publicações do pedido de verificação.");
        builder.Property(termo => termo.ProximaPublicacaoEm).HasComment("Data e hora da próxima publicação do pedido.");
        builder.Property(termo => termo.CreatedAt).HasComment("Data e hora de criação.");
        builder.Property(termo => termo.UpdatedAt).HasComment("Data e hora da última atualização.");
        builder.Property<uint>("Version").IsRowVersion();
    }

    private static void ConfigurarRelacoesEIndices(EntityTypeBuilder<TermoAssinadoDaBanca> builder)
    {
        builder.HasOne<DesignacaoNaBanca>().WithMany().HasForeignKey(termo => termo.DesignacaoId)
            .HasConstraintName("fk_termos_assinados_da_banca_designacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(termo => termo.DesignacaoId).IsUnique().HasDatabaseName("ux_termos_assinados_da_banca_vigente")
            .HasFilter("situacao IN ('PENDENTE', 'EM_VERIFICACAO', 'VERIFICADO')");
        builder.HasIndex(termo => termo.ProximaPublicacaoEm).HasDatabaseName("ix_termos_assinados_da_banca_verificacao")
            .HasFilter("situacao = 'EM_VERIFICACAO'");
        builder.HasIndex(item => item.DesignacaoId, "ix_termos_assinados_da_banca_designacao_id").HasDatabaseName("ix_termos_assinados_da_banca_designacao_id");
    }
}
