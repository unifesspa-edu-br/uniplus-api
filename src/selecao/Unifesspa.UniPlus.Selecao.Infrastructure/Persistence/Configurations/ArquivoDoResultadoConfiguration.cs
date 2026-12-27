namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Configuração EF Core dos arquivos dos documentos do resultado.</summary>
public sealed class ArquivoDoResultadoConfiguration : IEntityTypeConfiguration<ArquivoDoResultado>
{
    private const int TamanhoDoAnexo = 30;
    private const int TamanhoDoFormato = 4;

    private static readonly string SqlDosFormatosGerados =
        $"{SqlDosCodigosDeContrato.Literal(FormatoDeDocumento.Ods)}, {SqlDosCodigosDeContrato.Literal(FormatoDeDocumento.Pdf)}";

    public void Configure(EntityTypeBuilder<ArquivoDoResultado> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarColunas(builder);
        ConfigurarVinculoEIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<ArquivoDoResultado> builder) =>
        builder.ToTable("arquivos_do_resultado", tabela =>
        {
            tabela.HasComment("Arquivos de cada documento do resultado. Só recebe linhas.");
            tabela.HasCheckConstraint("ck_arquivos_do_resultado_formato", $"formato IN ({SqlDosFormatosGerados})");
            tabela.HasCheckConstraint("ck_arquivos_do_resultado_anexo", $"anexo IN ({SqlDosCodigosDeContrato.Lista<AnexoDoResultado>()})");
            tabela.HasCheckConstraint("ck_arquivos_do_resultado_parte", "parte BETWEEN 1 AND total_de_partes");
        });

    private static void ConfigurarColunas(EntityTypeBuilder<ArquivoDoResultado> builder)
    {
        builder.HasKey(a => a.Id).HasName("pk_arquivos_do_resultado");
        builder.Property(a => a.Id).ValueGeneratedNever().HasComment("Identificador do arquivo do resultado.");
        builder.Property(a => a.DocumentoDoResultadoId).HasComment("Documento do resultado a que o arquivo pertence.");
        builder.Property(a => a.Anexo).HasMaxLength(TamanhoDoAnexo).HasComment("Anexo do resultado a que o arquivo pertence.");
        builder.Property(a => a.Formato).HasMaxLength(TamanhoDoFormato).HasComment("Formato do arquivo.");
        builder.Property(a => a.Parte).HasComment("Posição do arquivo entre os do mesmo anexo e formato, a partir de 1.");
        builder.Property(a => a.TotalDePartes).HasComment("Quantidade de arquivos do anexo nesse formato.");
        builder.Property(a => a.DocumentoAPublicarId).HasComment("Registro do arquivo no armazenamento.");
        builder.PrimitiveCollection(a => a.InscricaoIds).IsRequired().UsePropertyAccessMode(PropertyAccessMode.Field)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Inscrições que aparecem no arquivo; lista vazia quando nenhuma aparece.");
    }

    private static void ConfigurarVinculoEIndices(EntityTypeBuilder<ArquivoDoResultado> builder)
    {
        builder.HasOne<DocumentoAPublicar>().WithMany().HasForeignKey(a => a.DocumentoAPublicarId)
            .HasConstraintName("fk_arquivos_do_resultado_documento_a_publicar").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => a.DocumentoAPublicarId).IsUnique().HasDatabaseName("ux_arquivos_do_resultado_documento_a_publicar");
        builder.HasIndex(a => new { a.DocumentoDoResultadoId, a.Anexo, a.Formato, a.Parte }).IsUnique()
            .HasDatabaseName("ux_arquivos_do_resultado_documento_anexo_formato_parte");
    }
}
