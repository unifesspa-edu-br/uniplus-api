namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class ReexameDeDocumentoConfiguration : IEntityTypeConfiguration<ReexameDeDocumento>
{
    public void Configure(EntityTypeBuilder<ReexameDeDocumento> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        builder.ToTable("reexames_de_documento", static tabela =>
        {
            tabela.HasComment("A conclusão da análise documental sobre cada documento reenviado no recurso. Só recebe inclusão.");
            tabela.HasCheckConstraint("ck_reexames_de_documento_cifra", RestricaoDoTextoCifrado.NaoVazio("conteudo_cifrado"));
        });
        builder.HasKey(r => r.Id);
        ConfigurarColunas(builder);
        ConfigurarAutoria(builder);
        ConfigurarReferencias(builder);
    }

    private static void ConfigurarColunas(EntityTypeBuilder<ReexameDeDocumento> builder)
    {
        builder.Property(r => r.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Identificador da conclusão, repetido dentro do conteúdo cifrado.");
        builder.Property(r => r.VersaoDoRecursoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Versão do recurso que trouxe o documento.");
        builder.Property(r => r.ExigenciaId).ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasComment("Exigência de documento reexaminada.");
        builder.Property(r => r.OcorrenciaId).HasComment("Pessoa da família de quem é o documento; vazia quando é da própria pessoa.");
        builder.Property(r => r.BancaId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Banca que reexaminou.");
        builder.Property(r => r.Conteudo).HasColumnName("conteudo_cifrado").HasColumnType("bytea").IsRequired()
            .HasConversion(conteudo => conteudo.ParaBytes(), bytes => ConteudoCifradoDoParecer.Reidratar(bytes))
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasComment("A conclusão do reexame, cifrada.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<ReexameDeDocumento> builder)
    {
        builder.Property(r => r.DesignacaoId).HasComment("Designação de quem concluiu.");
        builder.Property(r => r.ConcluidoPorEmissor).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .HasComment("Emissor da conta de quem concluiu.");
        builder.Property(r => r.ConcluidoPorContaId).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .HasComment("Conta de quem concluiu.");
        builder.Property(r => r.ConcluidoEm).HasComment("Instante da conclusão.");
    }

    private static void ConfigurarReferencias(EntityTypeBuilder<ReexameDeDocumento> builder)
    {
        builder.HasOne<VersaoDoRecurso>().WithMany().HasForeignKey(r => r.VersaoDoRecursoId)
            .HasConstraintName("fk_reexames_de_documento_versao").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DesignacaoNaBanca>().WithMany().HasForeignKey(r => new { r.DesignacaoId, r.BancaId })
            .HasPrincipalKey(d => new { d.Id, d.BancaId })
            .HasConstraintName("fk_reexames_de_documento_designacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => new { r.VersaoDoRecursoId, r.ExigenciaId, r.OcorrenciaId, r.BancaId }).IsUnique().AreNullsDistinct(false)
            .HasDatabaseName("ux_reexames_de_documento_versao_documento");
        builder.HasIndex(r => new { r.DesignacaoId, r.BancaId }).HasDatabaseName("ix_reexames_de_documento_designacao");
    }
}
