namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
/// <summary>Configuração EF Core das vagas de cada modalidade da oferta, num cálculo registrado.</summary>
public sealed class VagasDaOfertaNoCalculoConfiguration : IEntityTypeConfiguration<VagasDaOfertaNoCalculo>
{
    public void Configure(EntityTypeBuilder<VagasDaOfertaNoCalculo> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        builder.HasKey(v => new { v.CalculoId, v.OfertaCursoOrigemId, v.Modalidade }).HasName("pk_vagas_da_oferta_no_calculo");
        builder.Property(v => v.CalculoId).HasComment("Cálculo da classificação.");
        builder.Property(v => v.OfertaCursoOrigemId).HasComment("Oferta de curso.");
        builder.Property(v => v.Modalidade).HasMaxLength(PreenchimentoDasVagas.CodigoDaModalidadeMaxLength).IsRequired()
            .HasComment("Código da modalidade a que as vagas pertencem.");
        builder.Property(v => v.Ofertadas).HasComment("Vagas ofertadas na modalidade: a soma das outras quatro quantidades.");
        builder.Property(v => v.Preenchidas).HasComment("Vagas da modalidade ocupadas, inclusive por quem concorre em outra.");
        builder.Property(v => v.SemCandidato).HasComment("Vagas que ninguém ocupou, depois do remanejamento.");
        builder.Property(v => v.EmDisputa).HasComment("Vagas disputadas por pessoas empatadas sem critério que as separe.");
        builder.Property(v => v.NaoCalculadas).HasComment("Vagas que dependem de uma disputa ainda sem decisão, neste curso ou em outro.");
        builder.Property(v => v.ModalidadeUtilizadaNaDisputa).HasMaxLength(PreenchimentoDasVagas.CodigoDaModalidadeMaxLength)
            .HasComment("Modalidade pela qual as pessoas empatadas concorrem às vagas em disputa; vazia sem disputa.");
    }

    private static void ConfigurarTabela(EntityTypeBuilder<VagasDaOfertaNoCalculo> builder) =>
        builder.ToTable("vagas_da_oferta_no_calculo", tabela =>
        {
            tabela.HasComment("O que aconteceu com as vagas de cada modalidade da oferta em um cálculo da classificação. Só recebe linhas.");
            tabela.HasCheckConstraint("ck_vagas_da_oferta_no_calculo_quantidades",
                "ofertadas >= 0 AND preenchidas >= 0 AND sem_candidato >= 0 AND em_disputa >= 0 AND nao_calculadas >= 0");
            tabela.HasCheckConstraint("ck_vagas_da_oferta_no_calculo_soma", "ofertadas = preenchidas + sem_candidato + em_disputa + nao_calculadas");
            tabela.HasCheckConstraint("ck_vagas_da_oferta_no_calculo_modalidade_da_disputa",
                "(em_disputa > 0) = (modalidade_utilizada_na_disputa IS NOT NULL)");
            tabela.HasCheckConstraint("ck_vagas_da_oferta_no_calculo_nao_calculadas", "nao_calculadas = 0 OR (sem_candidato = 0 AND em_disputa = 0)");
            tabela.HasCheckConstraint("ck_vagas_da_oferta_no_calculo_em_disputa", "em_disputa = 0 OR (sem_candidato = 0 AND nao_calculadas = 0)");
        });
}
