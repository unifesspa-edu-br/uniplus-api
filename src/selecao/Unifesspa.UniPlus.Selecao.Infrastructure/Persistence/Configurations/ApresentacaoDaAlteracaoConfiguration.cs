namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class ApresentacaoDaAlteracaoConfiguration : IEntityTypeConfiguration<ApresentacaoDaAlteracao>
{
    public void Configure(EntityTypeBuilder<ApresentacaoDaAlteracao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("apresentacoes_da_alteracao", t =>
        {
            t.HasComment("Apresentação de documento em uma alteração em andamento.");
            t.HasCheckConstraint("ck_apresentacoes_da_alteracao_nome_do_documento_preenchido", "btrim(nome_do_documento) <> ''");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever().HasComment("Identificador da apresentação.");
        builder.Property(x => x.AlteracaoId).HasComment("Identificador da alteração.");
        builder.Property(x => x.ExigenciaId).HasComment("Identificador da exigência de documento.");
        builder.Property(x => x.MembroId).HasComment("Identificador da pessoa, quando houver.");
        builder.Property(x => x.NomeDoDocumento).HasMaxLength(200).IsRequired().ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Nome do documento.");
        builder.Property(x => x.CreatedAt).HasComment("Data e hora da criação.");
        builder.Property(x => x.UpdatedAt).HasComment("Data e hora da última alteração.");
        ConfigurarRelacionamento(builder);
    }

    private static void ConfigurarRelacionamento(EntityTypeBuilder<ApresentacaoDaAlteracao> builder)
    {
        builder.HasOne<AlteracaoEmAndamentoRecord>().WithMany().HasForeignKey(x => x.AlteracaoId)
            .HasConstraintName("fk_apresentacoes_da_alteracao_alteracoes_em_andamento").OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.AlteracaoId, x.ExigenciaId, x.MembroId }).IsUnique().AreNullsDistinct(false)
            .HasDatabaseName("ux_apresentacoes_da_alteracao_exigencia_membro");
    }
}
