namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal sealed class RevisaoDosConvitesDaSessaoConfiguration : IEntityTypeConfiguration<RevisaoDosConvitesDaSessao>
{
    public void Configure(EntityTypeBuilder<RevisaoDosConvitesDaSessao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        builder.HasKey(revisao => new { revisao.SessaoId, revisao.Finalidade });
        builder.HasOne<SessaoAgendada>().WithMany().HasForeignKey(revisao => revisao.SessaoId)
            .HasConstraintName("fk_revisoes_de_convites_da_sessao_sessao").OnDelete(DeleteBehavior.Restrict);
        ConfigurarCampos(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<RevisaoDosConvitesDaSessao> builder) =>
        builder.ToTable("revisoes_de_convites_da_sessao", static tabela =>
        {
            tabela.HasComment("Estado desejado dos convites de cada sala da sessão.");
            tabela.HasCheckConstraint("ck_revisoes_de_convites_da_sessao_finalidade", "finalidade IN (1, 2)");
            tabela.HasCheckConstraint("ck_revisoes_de_convites_da_sessao_situacao", "situacao IN (1, 2, 3)");
            tabela.HasCheckConstraint("ck_revisoes_de_convites_da_sessao_numeros", "numero > 0 AND revisao_dos_convidados >= 0 AND numero_da_remarcacao >= 0");
            tabela.HasCheckConstraint("ck_revisoes_de_convites_da_sessao_participacao",
                "participacao_da_entrevista_id IS NULL OR (finalidade = 1 AND situacao = 1)");
        });

    private static void ConfigurarCampos(EntityTypeBuilder<RevisaoDosConvitesDaSessao> builder)
    {
        builder.Property(revisao => revisao.SessaoId).HasComment("Sessão da sala.");
        builder.Property(revisao => revisao.Finalidade).HasComment("Finalidade da sala: entrevista ou discussão.");
        builder.Property(revisao => revisao.Numero).HasComment("Geração desejada, crescente na finalidade.");
        builder.Property(revisao => revisao.RevisaoDosConvidados).HasComment("Revisão da origem dos convidados da finalidade.");
        builder.Property(revisao => revisao.NumeroDaRemarcacao).HasComment("Número da remarcação considerada para os convites.");
        builder.Property(revisao => revisao.Situacao).HasComment("Situação da sessão considerada para os convites.");
        builder.Property(revisao => revisao.ParticipacaoDaEntrevistaId).ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Identificador da participação considerada na sala de entrevista ativa.");
    }
}
