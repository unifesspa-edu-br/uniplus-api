namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
/// <summary>Configuração EF Core das ofertas de curso de um cálculo registrado.</summary>
public sealed class OfertaDoCalculoConfiguration : IEntityTypeConfiguration<OfertaDoCalculo>
{
    private const int TamanhoDaSituacao = 30;

    public void Configure(EntityTypeBuilder<OfertaDoCalculo> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("ofertas_do_calculo", tabela =>
        {
            tabela.HasComment("Ofertas de curso de um cálculo da classificação, inclusive as que ninguém escolheu. Só recebe linhas.");
            tabela.HasCheckConstraint("ck_ofertas_do_calculo_situacao", $"situacao IN ({SqlDosCodigosDeContrato.Lista<SituacaoDaOfertaNoCalculo>()})");
        });
        builder.HasKey(o => new { o.CalculoId, o.OfertaCursoOrigemId }).HasName("pk_ofertas_do_calculo");
        builder.Property(o => o.CalculoId).HasComment("Cálculo da classificação.");
        builder.Property(o => o.OfertaCursoOrigemId).HasComment("Oferta de curso, guardada por valor: ela pertence à versão publicada.");
        builder.Property(o => o.Situacao).HasMaxLength(TamanhoDaSituacao).HasComment("Até onde as vagas da oferta foram preenchidas.");
        ConfigurarPartes(builder);
    }

    private static void ConfigurarPartes(EntityTypeBuilder<OfertaDoCalculo> builder)
    {
        builder.HasMany(o => o.Vagas).WithOne().HasForeignKey(v => new { v.CalculoId, v.OfertaCursoOrigemId })
            .HasConstraintName("fk_vagas_da_oferta_no_calculo_oferta").OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(o => o.Vagas).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(o => o.Participacoes).WithOne().HasForeignKey(p => new { p.CalculoId, p.OfertaCursoOrigemId })
            .HasConstraintName("fk_participacoes_na_classificacao_oferta").OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(o => o.Participacoes).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
