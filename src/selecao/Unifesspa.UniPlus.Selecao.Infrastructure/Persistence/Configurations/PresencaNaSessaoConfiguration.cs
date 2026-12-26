namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PresencaNaSessaoConfiguration : IEntityTypeConfiguration<PresencaNaSessao>
{
    public void Configure(EntityTypeBuilder<PresencaNaSessao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarParticipacao(builder);
        ConfigurarSituacao(builder);
        ConfigurarAutoria(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<PresencaNaSessao> builder)
    {
        builder.ToTable("presencas_na_sessao", static tabela =>
        {
            tabela.HasComment("Registros de presença e de falta das pessoas nas sessões das bancas. A correção é outro registro. Só recebe inclusão.");
            tabela.HasCheckConstraint("ck_presencas_na_sessao_situacao", $"situacao IN ({SqlDosCodigosDeContrato.Lista<SituacaoDaPresenca>()})");
            tabela.HasCheckConstraint("ck_presencas_na_sessao_motivo",
                $"(situacao = {SqlDosCodigosDeContrato.Literal(SituacaoDaPresenca.Falta)}) = (motivo_id IS NOT NULL)");
            tabela.HasCheckConstraint("ck_presencas_na_sessao_numeros", "numero >= 1 AND numero_da_alteracao >= 0");
            tabela.HasCheckConstraint("ck_presencas_na_sessao_justificativa", "justificativa_cifrada IS NULL OR numero > 1");
            tabela.HasCheckConstraint("ck_presencas_na_sessao_cifra", RestricaoDoTextoCifrado.Tamanho("justificativa_cifrada"));
        });
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Identificador do registro.");
    }

    private static void ConfigurarParticipacao(EntityTypeBuilder<PresencaNaSessao> builder)
    {
        builder.Property(p => p.ParticipacaoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Participação da pessoa que compareceu ou faltou.");
        builder.Property(p => p.Numero).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Ordem do registro entre os da mesma participação, a partir de 1.");
        builder.Property(p => p.NumeroDaAlteracao).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Última alteração da sessão quando o registro foi feito, zero sem nenhuma. O registro vale enquanto ela for a última.");
        builder.HasOne<ParticipanteDaSessao>().WithMany().HasForeignKey(p => p.ParticipacaoId)
            .HasConstraintName("fk_presencas_na_sessao_participacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => new { p.ParticipacaoId, p.Numero }).IsUnique().HasDatabaseName("ux_presencas_na_sessao_numero");
    }

    private static void ConfigurarSituacao(EntityTypeBuilder<PresencaNaSessao> builder)
    {
        // A situação fica sem cifra porque as consultas filtram por ela.
        builder.Property(p => p.Situacao).ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasMaxLength(8).IsRequired()
            .HasComment("Se a pessoa compareceu ou faltou.");
        builder.Property(p => p.MotivoId).ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Motivo da falta, entre os que o edital da chamada admite, vazio na presença. Sem chave estrangeira.");
        builder.Property(p => p.Justificativa).HasColumnName("justificativa_cifrada").HasColumnType("bytea")
            .HasConversion(texto => texto!.ParaBytes(), bytes => TextoSensivelCifrado.Reidratar(bytes))
            .ClassificaComo(ClassificacaoDeProtecao.Identificador)
            .HasComment("Justificativa da correção, guardada cifrada, vazia quando o registro não corrige outro.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<PresencaNaSessao> builder)
    {
        builder.Property(p => p.RegistradaPorEmissor).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .HasComment("Emissor da conta de quem registrou.");
        builder.Property(p => p.RegistradaPorContaId).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .HasComment("Conta de quem registrou.");
        builder.Property(p => p.RegistradaEm).HasComment("Instante do registro.");
    }
}
