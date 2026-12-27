namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class EncaminhamentoDoRecursoConfiguration : IEntityTypeConfiguration<EncaminhamentoDoRecurso>
{
    public void Configure(EntityTypeBuilder<EncaminhamentoDoRecurso> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("encaminhamentos_do_recurso", static tabela =>
        {
            tabela.HasComment("Banca que julga o recurso e versão que rege o julgamento. Vale o de maior número; a linha nunca é alterada nem apagada.");
            tabela.HasCheckConstraint("ck_encaminhamentos_do_recurso_numero", "numero >= 1");
            tabela.HasCheckConstraint("ck_encaminhamentos_do_recurso_autoria", "num_nonnulls(indicado_por_emissor, indicado_por_conta_id) IN (0, 2)");
        });
        ConfigurarColunas(builder);
        ConfigurarAutoria(builder);
        ConfigurarVinculos(builder);
        ConfigurarIndices(builder);
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<EncaminhamentoDoRecurso> builder)
    {
        builder.Property(encaminhamento => encaminhamento.IndicadoPorEmissor).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasComment("Emissor da conta de quem indicou a banca; nulo quando o sistema a escolheu.");
        builder.Property(encaminhamento => encaminhamento.IndicadoPorContaId).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasComment("Conta de quem indicou a banca; nula quando o sistema a escolheu.");
    }

    private static void ConfigurarColunas(EntityTypeBuilder<EncaminhamentoDoRecurso> builder)
    {
        builder.HasKey(encaminhamento => encaminhamento.Id);
        builder.HasAlternateKey(encaminhamento => new { encaminhamento.Id, encaminhamento.JulgamentoId })
            .HasName("uq_encaminhamentos_do_recurso_id_julgamento");
        builder.Property(encaminhamento => encaminhamento.Id).ValueGeneratedNever().HasComment("Identificador do encaminhamento.");
        builder.Property(encaminhamento => encaminhamento.JulgamentoId).HasComment("Julgamento encaminhado.");
        builder.Property(encaminhamento => encaminhamento.ProcessoSeletivoId).HasComment("Processo seletivo do julgamento, da banca e da versão.");
        builder.Property(encaminhamento => encaminhamento.BancaId).HasComment("Banca que julga o recurso.");
        builder.Property(encaminhamento => encaminhamento.VersaoRegenteId).HasColumnName("versao_configuracao_id")
            .HasComment("Versão da configuração do processo que rege o julgamento.");
        builder.Property(encaminhamento => encaminhamento.Numero).HasComment("Posição entre os encaminhamentos do julgamento, a partir de 1.");
        builder.Property(encaminhamento => encaminhamento.EncaminhadoEm).HasComment("Instante do encaminhamento.");
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<EncaminhamentoDoRecurso> builder)
    {
        builder.HasOne<IdentidadeDaBanca>().WithMany()
            .HasForeignKey(encaminhamento => new { encaminhamento.BancaId, encaminhamento.ProcessoSeletivoId })
            .HasPrincipalKey(banca => new { banca.Id, banca.ProcessoSeletivoId })
            .HasConstraintName("fk_encaminhamentos_do_recurso_banca").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<VersaoConfiguracao>().WithMany()
            .HasForeignKey(encaminhamento => new { encaminhamento.VersaoRegenteId, encaminhamento.ProcessoSeletivoId })
            .HasPrincipalKey(versao => new { versao.Id, versao.ProcessoSeletivoId })
            .HasConstraintName("fk_encaminhamentos_do_recurso_versao").OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurarIndices(EntityTypeBuilder<EncaminhamentoDoRecurso> builder)
    {
        // O processo depende do julgamento; na chave única, ele só faz o índice servir também à chave estrangeira composta.
        builder.HasIndex(encaminhamento => new { encaminhamento.JulgamentoId, encaminhamento.ProcessoSeletivoId, encaminhamento.Numero })
            .IsUnique().HasDatabaseName(IJulgamentosDeRecurso.ChaveDoNumeroDoEncaminhamento);
        builder.HasIndex(encaminhamento => new { encaminhamento.BancaId, encaminhamento.ProcessoSeletivoId })
            .HasDatabaseName("ix_encaminhamentos_do_recurso_banca_processo");
        builder.HasIndex(encaminhamento => new { encaminhamento.VersaoRegenteId, encaminhamento.ProcessoSeletivoId })
            .HasDatabaseName("ix_encaminhamentos_do_recurso_versao_processo");
    }
}
