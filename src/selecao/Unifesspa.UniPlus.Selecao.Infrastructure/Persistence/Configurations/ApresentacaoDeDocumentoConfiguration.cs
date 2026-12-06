namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812:Avoid uninstantiated internal classes",
    Justification = "Instanciada via EF Core ModelBuilder.ApplyConfigurationsFromAssembly por reflection.")]
internal sealed class ApresentacaoDeDocumentoConfiguration : IEntityTypeConfiguration<ApresentacaoDeDocumento>
{
    public void Configure(EntityTypeBuilder<ApresentacaoDeDocumento> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);

        builder.ToTable("apresentacoes_de_documento", t =>
        {
            t.HasComment("A apresentação de um documento exigido pela inscrição: a unidade que a exigência conta, com um ou mais arquivos.");
            t.HasCheckConstraint("ck_apresentacoes_de_documento_nome_do_documento_preenchido", "btrim(nome_do_documento) <> ''");
            t.HasCheckConstraint("ck_apresentacoes_de_documento_pessoa_completa", "num_nulls(grupo_codigo, membro_id) IN (0, 2)");
        });

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.PreenchimentoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Identificador do preenchimento.");
        builder.Property(a => a.RecursoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Identificador do recurso, quando houver.");
        builder.HasOne<PreenchimentoDoFormularioRecord>().WithMany().HasForeignKey(a => a.PreenchimentoId)
            .HasConstraintName("fk_apresentacoes_de_documento_preenchimentos_do_formulario").OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(a => a.PreenchimentoId).HasDatabaseName("ix_apresentacoes_de_documento_preenchimento");

        builder.Property(a => a.ExigenciaId)
            .HasComment("O DocumentoExigido.Id da configuração congelada da versão da inscrição. Sem chave estrangeira para a configuração viva (ADR-0070).");
        builder.Property(a => a.GrupoCodigo).HasMaxLength(FormaDoGrupo.CodigoMaxLength)
            .ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Código do grupo da pessoa, quando houver.");
        builder.Property(a => a.MembroId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Identificador da pessoa, quando houver.");
        builder.HasOne<OcorrenciaDeGrupoDaInscricaoRecord>().WithMany()
            .HasForeignKey(a => new { a.InscricaoId, a.GrupoCodigo, a.MembroId })
            .HasPrincipalKey(o => new { o.InscricaoId, o.GrupoCodigo, o.MembroId })
            .HasConstraintName("fk_apresentacoes_de_documento_grupos_da_inscricao").OnDelete(DeleteBehavior.ClientNoAction);

        builder.HasIndex(a => new { a.InscricaoId, a.GrupoCodigo, a.MembroId })
            .HasDatabaseName("ix_apresentacoes_de_documento_pessoa");

        builder.Property(a => a.NomeDoDocumento)
            .IsRequired()
            .HasMaxLength(TamanhosMaximosDosDocumentos.NomeDoTipo)
            .HasComment("O nome do documento como a exigência o chamava no envio; dá nome ao arquivo baixado.");

        builder.Property(a => a.TipoDocumentoCodigo)
            .IsRequired()
            .HasMaxLength(TamanhosMaximosDosDocumentos.CodigoDoTipo)
            .HasComment("Código copiado da exigência ao criar o documento, para que o histórico e a leitura não dependam da versão.");

        // Os arquivos saem junto da inscrição: o descarte do rascunho não deixa linha órfã.
        builder.HasOne<InscricaoRecord>()
            .WithMany()
            .HasForeignKey(a => a.InscricaoId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(a => new { a.InscricaoId, a.RecursoId, a.ExigenciaId, a.GrupoCodigo, a.MembroId })
            .IsUnique().AreNullsDistinct(false).HasDatabaseName("ux_apresentacoes_de_documento_vigente");
    }
}
