namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// O mapeamento das respostas sobre o vínculo ativo de graduação. A chave é a inscrição e a chamada: ela decide, entre dois
/// pedidos simultâneos, qual resposta fica.
/// </summary>
public sealed class ConsultaDeVinculoRecordConfiguration : IEntityTypeConfiguration<ConsultaDeVinculoRecord>
{
    public const string NomeDaTabela = "consultas_de_vinculo";

    public void Configure(EntityTypeBuilder<ConsultaDeVinculoRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        builder.ToTable(NomeDaTabela, tabela =>
        {
            tabela.HasComment("Guarda, por inscrição e chamada, se a pessoa tem vínculo ativo de graduação na universidade. Só existe registro quando o sistema acadêmico respondeu.");
            tabela.HasCheckConstraint("ck_consultas_de_vinculo_numero_da_chamada", "numero_da_chamada > 0");
        });
        ConfigurarChave(builder);
        builder.Property(x => x.PossuiVinculo)
            .HasComment("Se a pessoa tem vínculo ativo de graduação, conforme a resposta do sistema acadêmico.");
        builder.Property(x => x.ConsultadaEm)
            .HasComment("Data e hora em que o sistema acadêmico respondeu. A resposta vale para a chamada inteira e não muda.");
    }

    private static void ConfigurarChave(EntityTypeBuilder<ConsultaDeVinculoRecord> builder)
    {
        builder.HasKey(x => new { x.InscricaoId, x.FaseChave, x.NumeroDaChamada }).HasName("pk_consultas_de_vinculo");
        builder.Property(x => x.InscricaoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Inscrição da pessoa a quem a resposta se refere.");
        builder.Property(x => x.FaseChave).HasMaxLength(ChaveLocal.ComprimentoMaximo).IsRequired().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Nome-chave da fase da chamada no documento de configuração.");
        builder.Property(x => x.NumeroDaChamada).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Número da chamada dentro da fase.");
        builder.HasOne<InscricaoRecord>().WithMany().HasForeignKey(x => x.InscricaoId)
            .HasConstraintName("fk_consultas_de_vinculo_inscricoes").OnDelete(DeleteBehavior.Cascade);
    }
}
