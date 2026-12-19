namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class PreenchimentoDasVagasConfiguration : IEntityTypeConfiguration<PreenchimentoDasVagas>
{
    public void Configure(EntityTypeBuilder<PreenchimentoDasVagas> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("preenchimentos_das_vagas", tabela => tabela.HasComment("Preenchimento das vagas do processo seletivo."));
        builder.HasKey(item => item.Id);
        ConfigurarDatas(builder);
        builder.Property(item => item.Id).ValueGeneratedNever().HasComment("Identificador do preenchimento das vagas.");
        builder.Property(item => item.ProcessoSeletivoId).HasComment("Identificador do processo seletivo.");
        ConfigurarRegras(builder);
        ConfigurarRelacoes(builder);
    }

    private static void ConfigurarDatas(EntityTypeBuilder<PreenchimentoDasVagas> builder)
    {
        builder.Property(item => item.CreatedAt).HasComment("Data e hora de criação.");
        builder.Property(item => item.UpdatedAt).HasComment("Data e hora da última alteração.");
    }

    private static void ConfigurarRegras(EntityTypeBuilder<PreenchimentoDasVagas> builder)
    {
        builder.OwnsOne(item => item.RegraDeOcupacao, regra => { regra.ConfigurarReferenciaRegra("regra_de_ocupacao"); regra.Property(item => item.Codigo).HasComment("Código da regra de ocupação."); regra.Property(item => item.Versao).HasComment("Versão da regra de ocupação."); regra.Property(item => item.Hash).HasComment("Resumo da regra de ocupação."); });
        builder.OwnsOne(item => item.RegraDoQuadro, regra => { regra.ConfigurarReferenciaRegra("regra_do_quadro"); regra.Property(item => item.Codigo).HasComment("Código da regra do quadro."); regra.Property(item => item.Versao).HasComment("Versão da regra do quadro."); regra.Property(item => item.Hash).HasComment("Resumo da regra do quadro."); });
        builder.OwnsOne(item => item.RegraDoMomento, regra => { regra.ConfigurarReferenciaRegra("regra_do_momento"); regra.Property(item => item.Codigo).HasComment("Código da regra do momento."); regra.Property(item => item.Versao).HasComment("Versão da regra do momento."); regra.Property(item => item.Hash).HasComment("Resumo da regra do momento."); });
        builder.Navigation(item => item.RegraDeOcupacao).IsRequired();
        builder.Navigation(item => item.RegraDoQuadro).IsRequired();
    }

    private static void ConfigurarRelacoes(EntityTypeBuilder<PreenchimentoDasVagas> builder)
    {
        builder.HasOne<ProcessoSeletivo>().WithOne(item => item.Preenchimento).HasForeignKey<PreenchimentoDasVagas>(item => item.ProcessoSeletivoId).HasConstraintName("fk_preenchimentos_das_vagas_processo").OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(item => item.ProcessoSeletivoId).IsUnique().HasDatabaseName("ux_preenchimentos_das_vagas_processo");
        builder.HasMany(item => item.OrdemDeOcupacao).WithOne().HasForeignKey(item => item.PreenchimentoDasVagasId).HasConstraintName("fk_posicoes_da_ordem_de_ocupacao_preenchimento").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(item => item.Linhas).WithOne().HasForeignKey(item => item.PreenchimentoDasVagasId).HasConstraintName("fk_linhas_de_remanejamento_preenchimento").OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(item => item.OrdemDeOcupacao).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(item => item.Linhas).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
