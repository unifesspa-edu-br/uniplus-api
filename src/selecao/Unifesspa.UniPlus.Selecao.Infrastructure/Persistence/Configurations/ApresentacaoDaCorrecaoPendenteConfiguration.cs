namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class ApresentacaoDaCorrecaoPendenteConfiguration : IEntityTypeConfiguration<ApresentacaoDaCorrecaoPendente>
{
    public void Configure(EntityTypeBuilder<ApresentacaoDaCorrecaoPendente> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("apresentacoes_correcao", t =>
        {
            t.HasComment("Documento incluído na correção pendente; seus arquivos ainda não integram o envio vigente e saem com a correção.");
            t.HasCheckConstraint("ck_apresentacoes_correcao_nome_do_documento_preenchido", "btrim(nome_do_documento) <> ''");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever().HasComment("Identificador próprio do documento incluído na correção, mantido enquanto ela existir.");
        builder.Property(x => x.CorrecaoPendenteId).HasComment("Correção pendente que contém o documento; apagado junto com ela.");
        builder.Property(x => x.ExigenciaId).HasComment("Exigência da configuração para a qual o documento foi incluído na correção.");
        builder.Property(x => x.MembroId).HasComment("Pessoa do grupo a quem a exigência se aplica; vazio quando o documento não é individualizado por pessoa.");
        builder.Property(x => x.NomeDoDocumento).HasMaxLength(TamanhosMaximosDosDocumentos.NomeDoTipo).IsRequired().ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Nome do tipo de documento copiado da exigência ao incluí-lo na correção, preservado mesmo se a configuração mudar.");
        ConfigurarRelacionamento(builder);
    }

    private static void ConfigurarRelacionamento(EntityTypeBuilder<ApresentacaoDaCorrecaoPendente> builder)
    {
        builder.HasOne<CorrecaoPendenteRecord>().WithMany().HasForeignKey(x => x.CorrecaoPendenteId)
            .HasConstraintName("fk_apresentacoes_correcao_correcoes_pendentes_inscricao").OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.CorrecaoPendenteId, x.ExigenciaId, x.MembroId }).IsUnique().AreNullsDistinct(false)
            .HasDatabaseName("ux_apresentacoes_correcao_exigencia_membro");
    }
}
