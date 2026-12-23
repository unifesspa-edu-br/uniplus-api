namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

internal sealed class NotaDaPropostaConfiguration : IEntityTypeConfiguration<NotaDaProposta>
{
    public void Configure(EntityTypeBuilder<NotaDaProposta> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarIdentificacao(builder);
        ConfigurarNota(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<NotaDaProposta> builder) =>
        builder.ToTable("notas_da_proposta", static tabela =>
        {
            tabela.HasComment("Nota do ENEM que a proposta corrige, por edição e área. A linha nunca é alterada nem apagada.");
            tabela.HasCheckConstraint("ck_notas_da_proposta_edicao", "edicao_codigo <> ''");
            tabela.HasCheckConstraint("ck_notas_da_proposta_area", $"area_codigo IN ({SqlDosCodigosDeContrato.Lista(AreaDoEnem.Todas)})");
            tabela.HasCheckConstraint("ck_notas_da_proposta_nota", "nota BETWEEN 0 AND 1000");
            tabela.HasCheckConstraint("ck_notas_da_proposta_situacao", $"situacao IN ({SqlDosCodigosDeContrato.Lista<SituacaoDaProvaNoEnem>()})");
            tabela.HasCheckConstraint("ck_notas_da_proposta_ausente",
                $"situacao <> {SqlDosCodigosDeContrato.Literal(SituacaoDaProvaNoEnem.Ausente)} OR nota = 0");
        });

    private static void ConfigurarIdentificacao(EntityTypeBuilder<NotaDaProposta> builder)
    {
        builder.HasKey(nota => nota.Id);
        builder.Property(nota => nota.Id).ValueGeneratedNever().HasComment("Identificador da nota.");
        builder.Property(nota => nota.PropostaId).HasComment("Proposta que corrige a nota.");
        builder.HasIndex(nota => new { nota.PropostaId, nota.EdicaoCodigo, nota.AreaCodigo }).IsUnique()
            .HasDatabaseName("ux_notas_da_proposta_edicao_area");
    }

    private static void ConfigurarNota(EntityTypeBuilder<NotaDaProposta> builder)
    {
        builder.Property(nota => nota.EdicaoCodigo).HasMaxLength(60).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Edição do ENEM da nota.");
        builder.Property(nota => nota.AreaCodigo).HasMaxLength(40).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Área de avaliação do ENEM.");
        builder.Property(nota => nota.Nota).HasPrecision(NotaDaProposta.DigitosDaNota, NotaDaProposta.CasasDaNota)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Nota corrigida da área, de 0 a 1000.");
        builder.Property(nota => nota.Situacao).HasMaxLength(8).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Se a pessoa fez a prova da área ou faltou.");
    }
}
