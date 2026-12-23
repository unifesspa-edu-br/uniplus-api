namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
/// <summary>Configuração EF Core da lista de espera de um cálculo registrado.</summary>
public sealed class ColocacaoNaListaDoCalculoConfiguration : IEntityTypeConfiguration<ColocacaoNaListaDoCalculo>
{
    public void Configure(EntityTypeBuilder<ColocacaoNaListaDoCalculo> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        builder.ToTable("colocacoes_na_lista_de_espera", tabela =>
        {
            tabela.HasComment("As colocações na lista de espera de cada modalidade da oferta, em um cálculo da classificação. Só recebe linhas.");
            tabela.HasCheckConstraint("ck_colocacoes_na_lista_de_espera_colocacao", "colocacao >= 1");
        });
        builder.HasKey(c => new { c.CalculoId, c.OfertaCursoOrigemId, c.Modalidade, c.Colocacao }).HasName("pk_colocacoes_na_lista_de_espera");
        builder.Property(c => c.CalculoId).HasComment("Cálculo da classificação.");
        builder.Property(c => c.OfertaCursoOrigemId).HasComment("Oferta de curso em que a pessoa espera vaga.");
        builder.Property(c => c.Modalidade).MapearModalidadeDaPessoa("Modalidade em que a pessoa espera vaga.");
        builder.Property(c => c.Colocacao).HasComment("Colocação na lista da modalidade, a partir de 1, sem repetição, inclusive entre pessoas empatadas.");
        builder.Property(c => c.InscricaoId).HasComment("Inscrição que espera vaga.");
        builder.HasIndex(c => new { c.CalculoId, c.InscricaoId, c.OfertaCursoOrigemId, c.Modalidade }).IsUnique()
            .HasDatabaseName("ux_colocacoes_na_lista_de_espera_inscricao");
        builder.HasOne<VagasDaOfertaNoCalculo>().WithMany().HasForeignKey(c => new { c.CalculoId, c.OfertaCursoOrigemId, c.Modalidade })
            .HasConstraintName("fk_colocacoes_na_lista_de_espera_vaga").OnDelete(DeleteBehavior.Restrict);
    }
}
