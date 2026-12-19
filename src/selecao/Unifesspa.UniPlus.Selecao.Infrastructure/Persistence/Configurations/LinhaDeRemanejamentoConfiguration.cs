namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class LinhaDeRemanejamentoConfiguration : IEntityTypeConfiguration<LinhaDeRemanejamento>
{
    public void Configure(EntityTypeBuilder<LinhaDeRemanejamento> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("linhas_de_remanejamento", tabela => tabela.HasComment("Registro de linha de remanejamento."));
        builder.HasKey(item => item.Id);
        ConfigurarDatas(builder);
        builder.Property(item => item.Id).ValueGeneratedNever().HasComment("Identificador da linha de remanejamento.");
        builder.Property(item => item.PreenchimentoDasVagasId).HasComment("Identificador do registro ao qual pertence.");
        builder.Property(item => item.Posicao).IsRequired().HasComment("Posição na sequência.");
        builder.Property(item => item.ModalidadeCodigo).HasMaxLength(PreenchimentoDasVagas.CodigoDaModalidadeMaxLength).IsRequired().HasComment("Código da modalidade.");
        ConfigurarRestricoes(builder);
        builder.HasMany(item => item.Destinos).WithOne().HasForeignKey(item => item.LinhaDeRemanejamentoId).HasConstraintName("fk_destinos_da_vaga_remanejada_linha").OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(item => item.Destinos).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigurarDatas(EntityTypeBuilder<LinhaDeRemanejamento> builder)
    {
        builder.Property(item => item.CreatedAt).HasComment("Data e hora de criação.");
        builder.Property(item => item.UpdatedAt).HasComment("Data e hora da última alteração.");
    }

    private static void ConfigurarRestricoes(EntityTypeBuilder<LinhaDeRemanejamento> builder)
    {
        builder.HasIndex(item => new { item.PreenchimentoDasVagasId, item.Posicao }).IsUnique().HasDatabaseName("ux_linhas_de_remanejamento_posicao");
        builder.HasIndex(item => new { item.PreenchimentoDasVagasId, item.ModalidadeCodigo }).IsUnique().HasDatabaseName("ux_linhas_de_remanejamento_modalidade");
        builder.ToTable(tabela => tabela.HasCheckConstraint("ck_linhas_de_remanejamento_positiva", "posicao >= 1"));
    }
}
