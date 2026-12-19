namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class PosicaoDaOrdemDeOcupacaoConfiguration : IEntityTypeConfiguration<PosicaoDaOrdemDeOcupacao>
{
    public void Configure(EntityTypeBuilder<PosicaoDaOrdemDeOcupacao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("posicoes_da_ordem_de_ocupacao", tabela => tabela.HasComment("Registro de posição na ordem de ocupação."));
        builder.HasKey(item => item.Id);
        ConfigurarDatas(builder);
        builder.Property(item => item.Id).ValueGeneratedNever().HasComment("Identificador da posição na ordem de ocupação.");
        builder.Property(item => item.PreenchimentoDasVagasId).HasComment("Identificador do registro ao qual pertence.");
        builder.Property(item => item.Posicao).IsRequired().HasComment("Posição na sequência.");
        builder.Property(item => item.ModalidadeCodigo).HasMaxLength(PreenchimentoDasVagas.CodigoDaModalidadeMaxLength).IsRequired().HasComment("Código da modalidade.");
        ConfigurarRestricoes(builder);
    }

    private static void ConfigurarDatas(EntityTypeBuilder<PosicaoDaOrdemDeOcupacao> builder)
    {
        builder.Property(item => item.CreatedAt).HasComment("Data e hora de criação.");
        builder.Property(item => item.UpdatedAt).HasComment("Data e hora da última alteração.");
    }

    private static void ConfigurarRestricoes(EntityTypeBuilder<PosicaoDaOrdemDeOcupacao> builder)
    {
        builder.HasIndex(item => new { item.PreenchimentoDasVagasId, item.Posicao }).IsUnique().HasDatabaseName("ux_posicoes_da_ordem_de_ocupacao_posicao");
        builder.HasIndex(item => new { item.PreenchimentoDasVagasId, item.ModalidadeCodigo }).IsUnique().HasDatabaseName("ux_posicoes_da_ordem_de_ocupacao_modalidade");
        builder.ToTable(tabela => tabela.HasCheckConstraint("ck_posicoes_da_ordem_de_ocupacao_positiva", "posicao >= 1"));
    }
}
