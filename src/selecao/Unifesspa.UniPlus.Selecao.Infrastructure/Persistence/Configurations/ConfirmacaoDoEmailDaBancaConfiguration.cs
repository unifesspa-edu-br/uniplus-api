namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Records;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

internal sealed class ConfirmacaoDoEmailDaBancaConfiguration : IEntityTypeConfiguration<ConfirmacaoDoEmailDaBanca>
{
    public void Configure(EntityTypeBuilder<ConfirmacaoDoEmailDaBanca> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        builder.ToTable("confirmacoes_do_email_da_banca", Restricoes);
        MapearOrigem(builder);
        MapearCodigo(builder);
    }

    private static void Restricoes(TableBuilder<ConfirmacaoDoEmailDaBanca> tabela)
    {
        tabela.HasComment(
            "Os códigos enviados para confirmar o endereço da entrevista por videoconferência. Só o último de cada convocação pode ser digitado.");
        tabela.HasCheckConstraint("ck_confirmacoes_do_email_da_banca_numero", "numero >= 1");
        tabela.HasCheckConstraint("ck_confirmacoes_do_email_da_banca_tentativas", "tentativas_restantes >= 0");
        tabela.HasCheckConstraint("ck_confirmacoes_do_email_da_banca_vencimento", "vence_em > enviado_em");
        tabela.HasCheckConstraint("ck_confirmacoes_do_email_da_banca_resumo_apagado", "confirmado_em IS NULL OR codigo_resumo IS NULL");
    }

    private static void MapearOrigem(EntityTypeBuilder<ConfirmacaoDoEmailDaBanca> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Distingue este pedido de código dos demais.");
        builder.Property(c => c.InscricaoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("A inscrição de quem pediu o código.");
        builder.Property(c => c.ConvocacaoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("A convocação, do módulo Ingresso; sem chave estrangeira.");
        builder.Property(c => c.Numero).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("A ordem do pedido na convocação.");
        builder.Property(c => c.Endereco).HasMaxLength(320).IsRequired().HasComment("O endereço que recebeu o código.");

        // A inscrição apagada leva junto os endereços que ela informou.
        builder.HasOne<InscricaoRecord>().WithMany().HasForeignKey(c => c.InscricaoId)
            .HasConstraintName("fk_confirmacoes_do_email_da_banca_inscricoes").OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(c => new { c.ConvocacaoId, c.Numero }).IsUnique()
            .HasDatabaseName("ux_confirmacoes_do_email_da_banca_convocacao_numero");
        builder.HasIndex(c => c.InscricaoId).HasDatabaseName("ix_confirmacoes_do_email_da_banca_inscricao_id");
    }

    private static void MapearCodigo(EntityTypeBuilder<ConfirmacaoDoEmailDaBanca> builder)
    {
        builder.Property(c => c.CodigoResumo).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("O resumo com chave do código; apagado no acerto, no fim das tentativas, no pedido seguinte ou depois do vencimento.");
        builder.Property(c => c.PedidoDeEmailId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("O pedido de e-mail que leva o código.");
        builder.Property(c => c.EnviadoEm).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Quando o código foi pedido.");
        builder.Property(c => c.VenceEm).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Até quando o código pode ser digitado.");
        builder.Property(c => c.TentativasRestantes).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Quantas vezes o código ainda pode ser digitado errado.");
        builder.Property(c => c.ConfirmadoEm).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Quando o endereço foi confirmado com este código.");
    }
}
