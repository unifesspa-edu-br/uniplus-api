namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

public sealed class DocumentoAPublicarConfiguration : IEntityTypeConfiguration<DocumentoAPublicar>
{
    public void Configure(EntityTypeBuilder<DocumentoAPublicar> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        ConfigurarTabela(builder);
        ConfigurarIdentificacao(builder);
        ConfigurarArquivo(builder);
        ConfigurarDatasEIndice(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<DocumentoAPublicar> builder)
    {
        builder.ToTable("documentos_a_publicar", t =>
        {
            t.HasComment("Documentos enviados para publicação em um processo seletivo.");
            t.HasCheckConstraint("ck_documentos_a_publicar_finalidade", $"finalidade IN ({SqlDosCodigosDeContrato.Lista<FinalidadeDoDocumento>()})");
            t.HasCheckConstraint("ck_documentos_a_publicar_formato", $"formato IN ({SqlDosCodigosDeContrato.Lista<FormatoDeDocumento>()})");
            t.HasCheckConstraint(
                "ck_documentos_a_publicar_planilha_gerada",
                $"formato <> {SqlDosCodigosDeContrato.Literal(FormatoDeDocumento.Ods)} OR finalidade = {SqlDosCodigosDeContrato.Literal(FinalidadeDoDocumento.AnexoDoResultado)}");
            t.HasCheckConstraint(
                "ck_documentos_a_publicar_arquivo_gerado",
                $"(arquivo_gerado_id IS NOT NULL) = (finalidade = {SqlDosCodigosDeContrato.Literal(FinalidadeDoDocumento.ListaAssinada)})");
            t.HasCheckConstraint(
                "ck_documentos_a_publicar_lista_assinada_pdf",
                $"finalidade <> {SqlDosCodigosDeContrato.Literal(FinalidadeDoDocumento.ListaAssinada)} OR formato = {SqlDosCodigosDeContrato.Literal(FormatoDeDocumento.Pdf)}");
            t.HasCheckConstraint("ck_documentos_a_publicar_situacao", $"situacao IN ({SqlDosCodigosDeContrato.Lista<StatusArquivoEnviado>()})");
            t.HasCheckConstraint("ck_documentos_a_publicar_fase", $"fase_id IS NULL OR finalidade = '{FinalidadeDoDocumento.DocumentoDeAto.Codigo()}'");
            t.HasCheckConstraint("ck_documentos_a_publicar_apresentacao_no_edital", $"(ordem_no_edital IS NULL AND nome_no_edital IS NULL) OR (ordem_no_edital IS NOT NULL AND nome_no_edital IS NOT NULL AND finalidade = '{FinalidadeDoDocumento.AnexoDoEdital.Codigo()}')");
        });
    }

    private static void ConfigurarIdentificacao(EntityTypeBuilder<DocumentoAPublicar> builder)
    {
        builder.HasKey(d => d.Id);
        // Guid v7 gerado no domínio (EntityBase) — mesma convenção de ProcessoSeletivoConfiguration.
        builder.Property(d => d.Id).ValueGeneratedNever().HasComment("Identificador do documento.");

        builder.Property(d => d.Finalidade).HasMaxLength(19).HasComment("Finalidade do documento.").IsRequired();
        builder.Property(d => d.FaseId).HasComment("Identificador da fase para cujos atos o arquivo foi enviado. Nulo quando quem o enviou foi a unidade dona do processo. A coluna não tem chave estrangeira porque a retificação do edital pode retirar a fase que ainda não começou, e o documento continua gravado.");
        builder.Property(d => d.ArquivoGeradoId).HasComment("Registro desta mesma tabela com o PDF gerado pelo sistema que este arquivo devolve assinado; vazio nas outras finalidades.");
        builder.HasOne<DocumentoAPublicar>().WithMany().HasForeignKey(d => d.ArquivoGeradoId)
            .HasConstraintName("fk_documentos_a_publicar_arquivo_gerado").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(d => d.ArquivoGeradoId).HasFilter("arquivo_gerado_id IS NOT NULL")
            .HasDatabaseName("ix_documentos_a_publicar_arquivo_gerado");
        builder.Property(d => d.NomeArquivo).HasComment("Nome do arquivo recebido no download.").HasMaxLength(DocumentoAPublicar.NomeArquivoMaxLength).IsRequired();
        builder.Property(d => d.Formato).HasMaxLength(4).HasComment("Formato do documento.").IsRequired();
    }

    private static void ConfigurarArquivo(EntityTypeBuilder<DocumentoAPublicar> builder)
    {
        builder.Property(d => d.ObjectKey).HasMaxLength(500).HasComment("Chave do arquivo enviado no armazenamento privado.").IsRequired();
        builder.Property(d => d.ObjectKeyConfirmado).HasMaxLength(500).HasComment("Chave da cópia gravada na confirmação; vazia antes dela e depois que o arquivo é apagado.");
        builder.Property(d => d.Situacao).HasMaxLength(20).HasComment("Situação do envio.").IsRequired();
        builder.Property(d => d.ETag).HasColumnName("etag").HasMaxLength(ETagDoArmazenamento.MaxLength).HasComment("ETag do arquivo enviado.");
        builder.Property(d => d.MotivoDaRecusa)
            .HasMaxLength(40).HasComment("Motivo da recusa na verificação.");
        builder.Ignore(d => d.Mensagem);
        builder.Ignore(d => d.ChaveDefinitivaARemover);
        builder.Ignore(d => d.ChaveDefinitivaPrevista);
        builder.Property(d => d.HashSha256).HasMaxLength(64).HasComment("Hash SHA-256 do arquivo confirmado, quando houver.");
    }

    private static void ConfigurarDatasEIndice(EntityTypeBuilder<DocumentoAPublicar> builder)
    {
        builder.Property(d => d.ExpiraEm).HasComment("Data e hora em que o prazo de envio termina.");
        builder.Property(d => d.TamanhoBytes).HasComment("Tamanho do arquivo confirmado em bytes, quando houver.");
        builder.Property(d => d.ConfirmadoEm).HasComment("Data e hora da confirmação do envio, quando houver.");
        builder.OwnsOne(d => d.ApresentacaoNoEdital, apresentacao =>
        {
            apresentacao.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
            apresentacao.Property(a => a.Ordem).HasColumnName("ordem_no_edital");
            apresentacao.Property(a => a.Nome).HasColumnName("nome_no_edital").HasMaxLength(Domain.ValueObjects.AnexoDoEdital.NomeArquivoMaxLength);
        });
        builder.Property(d => d.ProcessoSeletivoId).HasComment("Identificador do processo seletivo para o qual o documento foi enviado. Antes da primeira publicação é o identificador do rascunho do processo, que a publicação mantém como identificador do processo; por isso a coluna não tem chave estrangeira, e a aplicação confere que o rascunho ou o processo existe.");
        builder.Ignore(d => d.NomeNoEdital);
        builder.Ignore(d => d.Extensao);
        builder.Ignore(d => d.TipoDeMidia);

        builder.HasIndex(d => new { d.ProcessoSeletivoId, d.CreatedAt, d.Id })
            .IsDescending(false, true, true)
            .HasDatabaseName("ix_documentos_a_publicar_processo_recentes");
    }

}
