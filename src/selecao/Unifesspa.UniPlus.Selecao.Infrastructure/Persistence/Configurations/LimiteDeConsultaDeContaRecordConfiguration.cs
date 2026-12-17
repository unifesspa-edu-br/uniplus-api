namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// O mapeamento da contagem de consultas de conta. A gravação é o <c>INSERT ... ON CONFLICT DO UPDATE</c> de
/// <see cref="Repositories.LimiteDeConsultasDeContaNoPostgres"/>; o mapeamento existe para a tabela, os nomes e a
/// classificação entrarem no modelo.
/// </summary>
public sealed class LimiteDeConsultaDeContaRecordConfiguration : IEntityTypeConfiguration<LimiteDeConsultaDeContaRecord>
{
    public const string NomeDaTabela = "limites_de_consulta_de_conta";
    public const int TamanhoDoResumo = 64;

    public void Configure(EntityTypeBuilder<LimiteDeConsultaDeContaRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable(NomeDaTabela, tabela =>
        {
            tabela.HasComment("Conta as consultas de conta pelo CPF de cada pessoa que consulta, no período em curso. Guarda só o resumo da conta de quem consulta.");
            tabela.HasCheckConstraint("ck_limites_de_consulta_de_conta_quantidade", "quantidade > 0");
            tabela.HasCheckConstraint("ck_limites_de_consulta_de_conta_permitida", "quantidade_permitida > 0");
            tabela.HasCheckConstraint("ck_limites_de_consulta_de_conta_periodo", "vence_em > inicio_do_periodo");
        });

        builder.HasKey(x => x.ResumoDaConta).HasName("pk_limites_de_consulta_de_conta");
        builder.Property(x => x.ResumoDaConta).HasMaxLength(TamanhoDoResumo).IsFixedLength().IsRequired().ValueGeneratedNever()
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasComment("Resumo SHA-256, em hexadecimal, do emissor e do identificador da conta de quem consulta. Não leva o CPF nem a conta procurada.");
        builder.Property(x => x.Quantidade)
            .HasComment("Quantas consultas foram reservadas no período em curso; passa do limite em um quando há excesso.");
        builder.Property(x => x.QuantidadePermitida)
            .HasComment("Quantas consultas o período em curso permite: a quantidade configurada no instante em que ele começou. Mudança da configuração vale só no período seguinte.");
        builder.Property(x => x.InicioDoPeriodo)
            .HasComment("Instante, do banco de dados, da primeira reserva do período em curso.");
        builder.Property(x => x.VenceEm)
            .HasComment("Instante em que o período termina e a contagem recomeça do zero.");

        builder.HasIndex(x => x.VenceEm).HasDatabaseName("ix_limites_de_consulta_de_conta_vence_em");
    }
}
