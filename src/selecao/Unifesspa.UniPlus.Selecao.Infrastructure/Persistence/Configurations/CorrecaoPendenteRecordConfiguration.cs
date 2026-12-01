namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class CorrecaoPendenteRecordConfiguration : IEntityTypeConfiguration<CorrecaoPendenteRecord>
{
    public void Configure(EntityTypeBuilder<CorrecaoPendenteRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("correcoes_pendentes_inscricao", t => t.HasComment("O que a pessoa candidata mudou depois do envio e ainda não enviou de novo, cifrado; não vale até o novo envio. Há uma por formulário enviado; é apagada no novo envio aceito, no descarte pela pessoa candidata ou no encerramento do processo seletivo; continua guardada depois do fim do prazo e volta a valer se o prazo for reaberto."));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever().HasComment("Identificador próprio da correção pendente, mantido até seu descarte ou envio.");
        builder.Property(x => x.InscricaoId).HasComment("Inscrição a que esta correção pendente pertence; apagada junto com ela.");
        builder.Property(x => x.PreenchimentoId).HasComment("Preenchimento enviado ao qual as alterações pendentes se referem; há no máximo uma correção por preenchimento.");
        builder.Property(x => x.ConteudoCifrado).HasColumnType("bytea").IsRequired().ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasComment("Alterações ainda não enviadas, cifradas por inteiro para proteger as respostas.");
        ConfigurarRelacionamentos(builder);
    }

    private static void ConfigurarRelacionamentos(EntityTypeBuilder<CorrecaoPendenteRecord> builder)
    {
        builder.HasOne<InscricaoRecord>().WithMany().HasForeignKey(x => x.InscricaoId)
            .HasConstraintName("fk_correcoes_pendentes_inscricao_inscricoes").OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<PreenchimentoDoFormularioRecord>().WithMany().HasForeignKey(x => x.PreenchimentoId)
            .HasConstraintName("fk_correcoes_pendentes_inscricao_preenchimentos_do_formulario").OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => x.PreenchimentoId).IsUnique().HasDatabaseName("ux_correcoes_pendentes_inscricao_preenchimento");
    }
}
