namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class PreenchimentoDoFormularioRecordConfiguration : IEntityTypeConfiguration<PreenchimentoDoFormularioRecord>
{
    public void Configure(EntityTypeBuilder<PreenchimentoDoFormularioRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarIdentificacao(builder);
        ConfigurarEnvio(builder);
        ConfigurarRelacionamentos(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<PreenchimentoDoFormularioRecord> builder)
    {
        builder.ToTable("preenchimentos_do_formulario", t =>
        {
            t.HasComment("Preenchimento de um formulário da inscrição.");
            t.HasCheckConstraint("ck_preenchimentos_do_formulario_formulario_do_motivo", $"motivo <> {SqlDosCodigosDeContrato.Literal(MotivoDoPreenchimento.Formulario)} OR formulario_codigo IS NOT NULL");
            t.HasCheckConstraint("ck_preenchimentos_do_formulario_formulario_codigo_formato", $"formulario_codigo IS NULL OR formulario_codigo ~ '{FormatoDoCodigo.ExpressaoNoBanco}'");
            t.HasCheckConstraint("ck_preenchimentos_do_formulario_motivo", $"motivo IN ({SqlDosCodigosDeContrato.Lista<MotivoDoPreenchimento>()})");
            t.HasCheckConstraint("ck_preenchimentos_do_formulario_situacao", $"situacao IN ({SqlDosCodigosDeContrato.Lista<SituacaoDoPreenchimento>()})");
            t.HasCheckConstraint("ck_preenchimentos_do_formulario_envio", $"(situacao = {SqlDosCodigosDeContrato.Literal(SituacaoDoPreenchimento.Enviado)}) = (enviado_em IS NOT NULL) AND (prazo_encerrado_no_fim IS NULL OR situacao = {SqlDosCodigosDeContrato.Literal(SituacaoDoPreenchimento.Enviado)})");
        });
    }

    private static void ConfigurarIdentificacao(EntityTypeBuilder<PreenchimentoDoFormularioRecord> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Identificador do preenchimento.");
        b.Property(x => x.InscricaoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Identificador da inscrição.");
        b.Property(x => x.FormularioCodigo).HasMaxLength(CodigoDoFormulario.TamanhoMaximo).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Código do formulário, quando houver.");
        b.Property(x => x.FaseChave).HasMaxLength(ChaveLocal.ComprimentoMaximo).IsRequired().ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Chave da fase do preenchimento.");
        b.Property(x => x.VersaoConfiguracaoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Identificador da versão da configuração.");
        b.Property(x => x.Motivo).HasMaxLength(21).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Motivo do preenchimento.");
        b.Property(x => x.RecursoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Identificador do recurso, quando houver.");
        b.Property(x => x.PedidoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Identificador do pedido, quando houver.");
    }

    private static void ConfigurarEnvio(EntityTypeBuilder<PreenchimentoDoFormularioRecord> b)
    {
        b.Property(x => x.Situacao).HasMaxLength(8).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Situação do preenchimento.");
        b.Property(x => x.EnviadoEm).HasComment("Data e hora do envio.");
        b.Property(x => x.EnviadoPor).HasMaxLength(255).HasComment("Identificador da conta que enviou.");
        b.Property(x => x.PrazoEncerradoNoFim).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Data e hora do encerramento do prazo.");
        b.Property(x => x.CreatedAt).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Data e hora da criação.");
        b.Property(x => x.UpdatedAt).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Data e hora da última alteração.");
    }

    private static void ConfigurarRelacionamentos(EntityTypeBuilder<PreenchimentoDoFormularioRecord> b)
    {
        b.HasOne<InscricaoRecord>().WithMany().HasForeignKey(x => x.InscricaoId)
            .HasConstraintName("fk_preenchimentos_do_formulario_inscricoes").OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => x.InscricaoId).HasDatabaseName("ix_preenchimentos_do_formulario_inscricao");
        b.HasIndex(x => new { x.InscricaoId, x.FormularioCodigo, x.RecursoId }).IsUnique().AreNullsDistinct(false)
            .HasFilter($"motivo = {SqlDosCodigosDeContrato.Literal(MotivoDoPreenchimento.Formulario)}")
            .HasDatabaseName("ux_preenchimentos_do_formulario_formulario");
    }
}
