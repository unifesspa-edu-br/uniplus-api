namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
/// <summary>Configuração EF Core das regras que eliminam cada edição do ENEM comparada, num cálculo registrado.</summary>
public sealed class EliminacaoNaEdicaoComparadaConfiguration : IEntityTypeConfiguration<EliminacaoNaEdicaoComparada>
{
    internal const int TamanhoDoCodigoDaRegra = 128;
    internal const int TamanhoDaVersaoDaRegra = 16;

    public void Configure(EntityTypeBuilder<EliminacaoNaEdicaoComparada> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        builder.ToTable("eliminacoes_da_classificacao", tabela =>
        {
            tabela.HasComment("As regras do edital que eliminam cada edição do ENEM comparada, em um cálculo da classificação. Só recebe linhas.");
            tabela.HasCheckConstraint("ck_eliminacoes_da_classificacao_posicao", "posicao_da_regra >= 0");
        });
        builder.HasKey(e => new { e.CalculoId, e.InscricaoId, e.OfertaCursoOrigemId, e.EtapaId, e.EdicaoCodigo, e.PosicaoDaRegra })
            .HasName("pk_eliminacoes_da_classificacao");
        builder.Property(e => e.CalculoId).HasComment("Cálculo da classificação.");
        builder.Property(e => e.InscricaoId).HasComment("Inscrição que indicou a edição.");
        builder.Property(e => e.OfertaCursoOrigemId).HasComment("Oferta de curso.");
        builder.Property(e => e.EtapaId).HasComment("Etapa do ENEM na versão publicada, guardada por valor.");
        builder.Property(e => e.EdicaoCodigo).HasMaxLength(EdicaoComparadaNaNotaConfiguration.TamanhoDaEdicao).IsRequired()
            .HasComment("Código da edição do ENEM eliminada.");
        builder.Property(e => e.PosicaoDaRegra).HasColumnType("smallint").HasComment("Posição da regra na lista de eliminações do processo, a partir de zero.");
        builder.Property(e => e.RegraCodigo).HasMaxLength(TamanhoDoCodigoDaRegra).IsRequired().HasComment("Código da regra de eliminação.");
        builder.Property(e => e.RegraVersao).HasMaxLength(TamanhoDaVersaoDaRegra).IsRequired().HasComment("Versão da regra de eliminação.");
    }
}
