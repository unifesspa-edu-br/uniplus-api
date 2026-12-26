namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

public sealed class ArquivoDoModeloDeDocumentoConfiguration : IEntityTypeConfiguration<ArquivoDoModeloDeDocumento>
{
    public void Configure(EntityTypeBuilder<ArquivoDoModeloDeDocumento> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarIdentificacao(builder);
        ConfigurarEnvio(builder);
        ConfigurarIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<ArquivoDoModeloDeDocumento> builder)
    {
        builder.ToTable("arquivos_modelo_documento", t =>
        {
            t.HasComment("Arquivos dos modelos de documento.");
            t.HasCheckConstraint("ck_arquivos_modelo_documento_formato", $"formato IN ({SqlDosCodigosDeContrato.Lista<FormatoDoArquivoDoModelo>()})");
            t.HasCheckConstraint("ck_arquivos_modelo_documento_situacao", $"situacao IN ({SqlDosCodigosDeContrato.Lista<SituacaoDoArquivoDoModelo>()})");
            t.HasCheckConstraint("ck_arquivos_modelo_documento_retirado_com_data", "situacao <> 'RETIRADO' OR retirado_em IS NOT NULL");
        });
    }

    private static void ConfigurarIdentificacao(EntityTypeBuilder<ArquivoDoModeloDeDocumento> builder)
    {
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever().HasComment("Identificador do arquivo.");
        builder.Property(a => a.ModeloDeDocumentoId).HasColumnName("modelo_documento_id").HasComment("Identificador do modelo.");
        builder.Property(a => a.Formato).HasMaxLength(4).IsRequired().HasComment("Formato do arquivo. Códigos: PDF, DOCX, XLSX, ODT, ODS.");
        builder.Property(a => a.Situacao).HasMaxLength(20).IsRequired().IsConcurrencyToken().HasComment("Situação do arquivo.");
        builder.Property(a => a.NomeArquivo).HasMaxLength(NomeDeArquivoEnviado.TamanhoMaximo).IsRequired().HasComment("Nome do arquivo enviado.");
        builder.Property(a => a.ObjectKey).HasMaxLength(500).IsRequired().HasComment("Chave do arquivo enviado.");
        builder.Property(a => a.ObjectKeyConfirmado).HasMaxLength(500).HasComment("Chave da cópia confirmada.");
    }

    private static void ConfigurarEnvio(EntityTypeBuilder<ArquivoDoModeloDeDocumento> builder)
    {
        builder.Property(a => a.ETag).HasColumnName("etag").HasMaxLength(ETagDoArmazenamento.MaxLength).HasComment("ETag do arquivo enviado.");
        builder.Property(a => a.MotivoDaRecusa).AdmiteSomente(MotivosDeRecusaSemOriginal.Valores)
            .HasMaxLength(40).HasComment("Motivo da recusa do arquivo.");
        builder.Ignore(a => a.Mensagem);
        builder.Property(a => a.ExpiraEm).HasComment("Fim do prazo de envio.");
        builder.Property(a => a.TamanhoBytes).HasComment("Tamanho do arquivo em bytes.");
        builder.Property(a => a.HashSha256).HasMaxLength(64).HasComment("Hash SHA-256 do arquivo.");
        builder.Property(a => a.ConfirmadoEm).HasComment("Data e hora da confirmação.");
        builder.Property(a => a.RetiradoEm).HasComment("Data e hora da retirada.");
        builder.Property(a => a.CopiadoAoAcervoEm).HasComment("Data e hora da cópia ao acervo público.");
        builder.Property(a => a.CreatedAt).HasComment("Data e hora de criação.");
        builder.Property(a => a.UpdatedAt).HasComment("Data e hora da última atualização.");
        IgnorarPropriedadesCalculadas(builder);
    }

    private static void IgnorarPropriedadesCalculadas(EntityTypeBuilder<ArquivoDoModeloDeDocumento> builder)
    {
        builder.Ignore(a => a.Extensao);
        builder.Ignore(a => a.TipoDeMidia);
        builder.Ignore(a => a.ChaveDefinitivaPrevista);
        builder.Ignore(a => a.ChaveNoAcervoPublico);
    }

    private static void ConfigurarIndices(EntityTypeBuilder<ArquivoDoModeloDeDocumento> builder)
    {
        builder.HasIndex(a => new { a.ModeloDeDocumentoId, a.Formato }).IsUnique()
            .HasFilter("situacao IN ('EM_VERIFICACAO','CONFIRMADO')").HasDatabaseName(RestricoesDoBanco.ArquivoDoModeloFormatoOcupado);
        builder.HasIndex(a => a.ExpiraEm).HasFilter("situacao = 'PENDENTE'").HasDatabaseName("ix_arquivos_modelo_documento_pendentes");
    }
}
