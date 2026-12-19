namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class DestinoDaVagaRemanejadaConfiguration : IEntityTypeConfiguration<DestinoDaVagaRemanejada>
{
    public void Configure(EntityTypeBuilder<DestinoDaVagaRemanejada> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("destinos_da_vaga_remanejada", tabela => tabela.HasComment("Registro de destino da vaga remanejada."));
        builder.HasKey(item => item.Id);
        ConfigurarDatas(builder);
        builder.Property(item => item.Id).ValueGeneratedNever().HasComment("Identificador da destino da vaga remanejada.");
        builder.Property(item => item.LinhaDeRemanejamentoId).HasComment("Identificador do registro ao qual pertence.");
        builder.Property(item => item.Ordem).IsRequired().HasComment("Posição na sequência.");
        builder.Property(item => item.ModalidadeCodigo).HasMaxLength(PreenchimentoDasVagas.CodigoDaModalidadeMaxLength).IsRequired().HasComment("Código da modalidade.");
        ConfigurarRestricoes(builder);
    }

    private static void ConfigurarDatas(EntityTypeBuilder<DestinoDaVagaRemanejada> builder)
    {
        builder.Property(item => item.CreatedAt).HasComment("Data e hora de criação.");
        builder.Property(item => item.UpdatedAt).HasComment("Data e hora da última alteração.");
    }

    private static void ConfigurarRestricoes(EntityTypeBuilder<DestinoDaVagaRemanejada> builder)
    {
        builder.HasIndex(item => new { item.LinhaDeRemanejamentoId, item.Ordem }).IsUnique().HasDatabaseName("ux_destinos_da_vaga_remanejada_posicao");
        builder.HasIndex(item => new { item.LinhaDeRemanejamentoId, item.ModalidadeCodigo }).IsUnique().HasDatabaseName("ux_destinos_da_vaga_remanejada_modalidade");
        builder.ToTable(tabela => tabela.HasCheckConstraint("ck_destinos_da_vaga_remanejada_positiva", "ordem >= 1"));
    }
}
