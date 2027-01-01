namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ParticipanteDaSessaoConfiguration : IEntityTypeConfiguration<ParticipanteDaSessao>
{
    public void Configure(EntityTypeBuilder<ParticipanteDaSessao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarSessaoEAvaliacao(builder);
        ConfigurarSucessao(builder);
        ConfigurarAutoria(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<ParticipanteDaSessao> builder)
    {
        builder.ToTable("participantes_da_sessao", static tabela =>
        {
            tabela.HasComment("Participações das pessoas convocadas nas sessões das bancas, na ordem em que foram incluídas. Só recebe inclusão.");
            tabela.HasCheckConstraint("ck_participantes_da_sessao_anterior", "participacao_anterior_id <> id");
            tabela.HasCheckConstraint("ck_participantes_da_sessao_autoria", "num_nonnulls(incluida_por_emissor, incluida_por_conta_id) IN (0, 2)");
            tabela.HasCheckConstraint("ck_participantes_da_sessao_motivo",
                "motivo_da_remarcacao_cifrado IS NULL OR participacao_anterior_id IS NOT NULL");
            tabela.HasCheckConstraint("ck_participantes_da_sessao_motivo_cifra",
                RestricaoDoTextoCifrado.Tamanho("motivo_da_remarcacao_cifrado"));
        });
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Identificador da participação.");
    }

    // Participar da sessão revela a autodeclaração ou a deficiência que a banca avalia. As duas colunas ficam sem cifra porque são chaves
    // estrangeiras.
    private static void ConfigurarSessaoEAvaliacao(EntityTypeBuilder<ParticipanteDaSessao> builder)
    {
        builder.Property(p => p.SessaoId).ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasComment("Sessão de que a pessoa participa.");
        builder.Property(p => p.AvaliacaoId).ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasComment("Avaliação que a banca faz da pessoa.");
        builder.HasOne<SessaoAgendada>().WithMany().HasForeignKey(p => p.SessaoId)
            .HasConstraintName("fk_participantes_da_sessao_sessao").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AvaliacaoDaConvocacao>().WithMany().HasForeignKey(p => p.AvaliacaoId)
            .HasConstraintName("fk_participantes_da_sessao_avaliacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.SessaoId).HasDatabaseName("ix_participantes_da_sessao_sessao");
        builder.HasIndex(p => p.AvaliacaoId, "ParticipacoesDaAvaliacao").HasDatabaseName("ix_participantes_da_sessao_avaliacao");
    }

    private static void ConfigurarSucessao(EntityTypeBuilder<ParticipanteDaSessao> builder)
    {
        builder.Property(p => p.ParticipacaoAnteriorId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Participação da mesma avaliação que esta sucede, vazia na primeira.");
        builder.HasAlternateKey(p => new { p.Id, p.AvaliacaoId }).HasName("uq_participantes_da_sessao_avaliacao");
        builder.HasOne<ParticipanteDaSessao>().WithMany().HasForeignKey(p => new { p.ParticipacaoAnteriorId, p.AvaliacaoId })
            .HasPrincipalKey(p => new { p.Id, p.AvaliacaoId })
            .HasConstraintName("fk_participantes_da_sessao_anterior").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.AvaliacaoId, "PrimeiraParticipacao").IsUnique().HasFilter("participacao_anterior_id IS NULL")
            .HasDatabaseName("ux_participantes_da_sessao_primeira");
        builder.HasIndex(p => new { p.ParticipacaoAnteriorId, p.AvaliacaoId }).IsUnique().HasFilter("participacao_anterior_id IS NOT NULL")
            .HasDatabaseName("ux_participantes_da_sessao_anterior");
        builder.Property(p => p.MotivoDaRemarcacao).HasColumnName("motivo_da_remarcacao_cifrado").HasColumnType("bytea")
            .HasConversion(texto => texto!.ParaBytes(), bytes => TextoSensivelCifrado.Reidratar(bytes))
            .ClassificaComo(ClassificacaoDeProtecao.Identificador)
            .HasComment("Motivo de a pessoa com presença registrada sair da sessão anterior, guardado cifrado, vazio nas demais.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<ParticipanteDaSessao> builder)
    {
        builder.Property(p => p.IncluidaPorEmissor).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres)
            .HasComment("Emissor da conta de quem incluiu a pessoa na sessão, vazio quando foi o sistema.");
        builder.Property(p => p.IncluidaPorContaId).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres)
            .HasComment("Conta de quem incluiu a pessoa na sessão, vazia quando foi o sistema.");
        builder.Property(p => p.IncluidaEm).HasComment("Instante em que a pessoa foi incluída na sessão.");
    }
}
