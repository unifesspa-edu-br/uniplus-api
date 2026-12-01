namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class AlteracaoEmAndamentoRecordConfiguration : IEntityTypeConfiguration<AlteracaoEmAndamentoRecord>
{
    public void Configure(EntityTypeBuilder<AlteracaoEmAndamentoRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("alteracoes_em_andamento", t => t.HasComment("Alteração ainda não enviada de um preenchimento."));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever().HasComment("Identificador da alteração.");
        builder.Property(x => x.InscricaoId).HasComment("Identificador da inscrição.");
        builder.Property(x => x.PreenchimentoId).HasComment("Identificador do preenchimento enviado.");
        builder.Property(x => x.ConteudoCifrado).HasColumnType("bytea").IsRequired().ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasComment("Conteúdo cifrado da alteração.");
        builder.Property(x => x.CreatedAt).HasComment("Data e hora da criação.");
        builder.Property(x => x.UpdatedAt).HasComment("Data e hora da última alteração.");
        ConfigurarRelacionamentos(builder);
    }

    private static void ConfigurarRelacionamentos(EntityTypeBuilder<AlteracaoEmAndamentoRecord> builder)
    {
        builder.HasOne<InscricaoRecord>().WithMany().HasForeignKey(x => x.InscricaoId)
            .HasConstraintName("fk_alteracoes_em_andamento_inscricoes").OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<PreenchimentoDoFormularioRecord>().WithMany().HasForeignKey(x => x.PreenchimentoId)
            .HasConstraintName("fk_alteracoes_em_andamento_preenchimentos_do_formulario").OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => x.PreenchimentoId).IsUnique().HasDatabaseName("ux_alteracoes_em_andamento_preenchimento");
    }
}
