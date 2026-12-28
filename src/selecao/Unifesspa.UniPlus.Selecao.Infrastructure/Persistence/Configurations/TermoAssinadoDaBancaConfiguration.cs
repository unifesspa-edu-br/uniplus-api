namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class TermoAssinadoDaBancaConfiguration : IEntityTypeConfiguration<TermoAssinadoDaBanca>
{
    private const int ChaveDoObjetoMaxLength = 200;

    public void Configure(EntityTypeBuilder<TermoAssinadoDaBanca> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarIdentificacaoEArquivo(builder);
        ConfigurarPessoas(builder);
        ConfigurarVerificacao(builder);
        ConfigurarRelacoesEIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<TermoAssinadoDaBanca> builder)
    {
        builder.ToTable("termos_assinados_da_banca", tabela =>
        {
            tabela.HasComment("Termos de confidencialidade assinados das pessoas que integram as bancas.");
            tabela.HasCheckConstraint("ck_termos_assinados_da_banca_situacao", "situacao IN ('PENDENTE', 'EM_VERIFICACAO', 'VERIFICADO', 'RECUSADO', 'REENVIO_NECESSARIO')");
            tabela.HasCheckConstraint("ck_termos_assinados_da_banca_tamanho", "tamanho_declarado_bytes > 0 AND (tamanho_bytes IS NULL OR tamanho_bytes > 0)");
            tabela.HasCheckConstraint("ck_termos_assinados_da_banca_verificado", "situacao <> 'VERIFICADO' OR (hash_sha256 IS NOT NULL AND tamanho_bytes IS NOT NULL AND verificado_em IS NOT NULL AND object_key_confirmado IS NOT NULL)");
            tabela.HasCheckConstraint("ck_termos_assinados_da_banca_recusado", "situacao <> 'RECUSADO' OR (motivo_da_recusa IS NOT NULL AND recusado_em IS NOT NULL)");
            tabela.HasCheckConstraint("ck_termos_assinados_da_banca_motivo",
                $"motivo_da_recusa IN ({SqlDosCodigosDeContrato.Lista(MotivosDeRecusaSemOriginal.Valores)})");
            tabela.HasCheckConstraint("ck_termos_assinados_da_banca_conta", "situacao = 'PENDENTE' OR (pessoa_emissor IS NOT NULL AND pessoa_conta_id IS NOT NULL)");
        });
    }

    private static void ConfigurarIdentificacaoEArquivo(EntityTypeBuilder<TermoAssinadoDaBanca> builder)
    {
        builder.HasKey(termo => termo.Id);
        builder.Property(termo => termo.Id).ValueGeneratedNever().HasComment("Identifica o registro do termo de confidencialidade enviado.");
        builder.Property(termo => termo.ProcessoSeletivoId).HasComment("Processo seletivo do termo.");
        builder.Property(termo => termo.PortariaId).HasComment("Portaria pela qual o arquivo foi enviado.");
        builder.Property(termo => termo.Situacao).HasMaxLength(20).HasComment("Situação da verificação do termo.");
        builder.Property(termo => termo.TamanhoDeclaradoBytes).HasComment("Tamanho declarado no pedido de envio.");
        builder.Property(termo => termo.TamanhoBytes).HasComment("Tamanho informado pela verificação.");
        builder.Property(termo => termo.ObjectKey).HasMaxLength(ChaveDoObjetoMaxLength).IsRequired().HasComment("Chave do arquivo enviado no armazenamento.");
        builder.Property(termo => termo.ObjectKeyConfirmado).HasMaxLength(ChaveDoObjetoMaxLength).HasComment("Chave da cópia verificada no armazenamento.");
        builder.Property(termo => termo.ETag).HasColumnName("etag").HasMaxLength(256).HasComment("Identificador da versão do objeto enviado.");
        builder.Property(termo => termo.HashSha256).HasMaxLength(64).HasComment("Resumo de integridade do conteúdo.");
    }

    private static void ConfigurarPessoas(EntityTypeBuilder<TermoAssinadoDaBanca> builder)
    {
        builder.Property(termo => termo.EnviadoPorEmissor).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .HasComment("Emissor da conta de quem pediu o envio.");
        builder.Property(termo => termo.EnviadoPorContaId).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .HasComment("Conta de quem pediu o envio.");
        builder.Property(termo => termo.Emissor).HasColumnName("pessoa_emissor").ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres)
            .HasComment("Emissor da conta da pessoa que assina o termo.");
        builder.Property(termo => termo.ContaId).HasColumnName("pessoa_conta_id").ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres)
            .HasComment("Conta da pessoa que assina o termo.");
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
        builder.Property(termo => termo.CreatedAt).HasComment("Data e hora de criação.");
        builder.Property(termo => termo.UpdatedAt).HasComment("Data e hora da última atualização.");
        builder.Property<uint>("Version").IsRowVersion();
    }

    private static void ConfigurarRelacoesEIndices(EntityTypeBuilder<TermoAssinadoDaBanca> builder)
    {
        builder.HasOne<PortariaDeDesignacao>().WithMany().HasForeignKey(termo => new { termo.PortariaId, termo.ProcessoSeletivoId })
            .HasPrincipalKey(portaria => new { portaria.Id, portaria.ProcessoSeletivoId })
            .HasConstraintName("fk_termos_assinados_da_banca_portaria").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(termo => termo.ExpiraEm).HasDatabaseName("ix_termos_assinados_da_banca_pendentes")
            .HasFilter("situacao = 'PENDENTE'");
    }
}
