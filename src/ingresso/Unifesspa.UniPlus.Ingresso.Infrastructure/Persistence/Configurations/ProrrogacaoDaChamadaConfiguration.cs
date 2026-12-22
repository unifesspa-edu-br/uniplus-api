namespace Unifesspa.UniPlus.Ingresso.Infrastructure.Persistence.Configurations;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

public sealed class ProrrogacaoDaChamadaConfiguration : IEntityTypeConfiguration<ProrrogacaoDaChamada>
{
    private const int IdentificadorDaContaMaxLength = 255;

    public void Configure(EntityTypeBuilder<ProrrogacaoDaChamada> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("prorrogacoes_da_chamada", static tabela =>
        {
            tabela.HasComment("Adiamentos do fim do envio de uma chamada. Só recebe inclusões.");
            tabela.HasCheckConstraint("ck_prorrogacoes_da_chamada_fim_novo_posterior", "fim_novo > fim_anterior");
        });
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        ConfigurarAdiamento(builder);
        ConfigurarAutoria(builder);
    }

    private static void ConfigurarAdiamento(EntityTypeBuilder<ProrrogacaoDaChamada> builder)
    {
        builder.Property(p => p.ChamadaId).HasComment("Chamada que teve o envio adiado.");
        builder.HasOne<Chamada>().WithMany().HasForeignKey(p => p.ChamadaId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(p => p.FimAnterior).HasComment("Fim do envio que valia antes.");
        builder.Property(p => p.FimNovo).HasComment("Fim do envio que passou a valer.");
        builder.Property(p => p.Motivo).HasMaxLength(MotivoInformado.MaximoDeCaracteres).IsRequired()
            .HasComment("Por que o envio foi adiado.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<ProrrogacaoDaChamada> builder)
    {
        builder.Property(p => p.ProrrogadoPor).ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasMaxLength(IdentificadorDaContaMaxLength).IsRequired().HasComment("A conta do token de quem adiou.");
        builder.Property(p => p.ProrrogadoPorNome).ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasMaxLength(IdentificadorDaContaMaxLength).HasComment("O nome de quem adiou, gravado no momento da ação.");
        builder.Property(p => p.ProrrogadoEm).HasComment("Instante do adiamento.");
    }
}
