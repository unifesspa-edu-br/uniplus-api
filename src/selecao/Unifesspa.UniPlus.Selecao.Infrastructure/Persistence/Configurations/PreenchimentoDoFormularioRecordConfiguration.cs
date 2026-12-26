namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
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
        ConfigurarConvocacao(builder);
        ConfigurarRelacionamentos(builder);
        ConfigurarPrazoDeRecurso(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<PreenchimentoDoFormularioRecord> builder)
    {
        builder.ToTable("preenchimentos_do_formulario", t =>
        {
            t.HasComment("Reúne as informações de cada preenchimento ligado à inscrição, desde o rascunho até o envio.");
            t.HasCheckConstraint("ck_preenchimentos_do_formulario_formulario_do_motivo", $"motivo <> {SqlDosCodigosDeContrato.Literal(MotivoDoPreenchimento.Formulario)} OR formulario_codigo IS NOT NULL");
            t.HasCheckConstraint("ck_preenchimentos_do_formulario_formulario_codigo_formato", $"formulario_codigo IS NULL OR formulario_codigo ~ '{FormatoDoCodigo.ExpressaoNoBanco}'");
            t.HasCheckConstraint("ck_preenchimentos_do_formulario_motivo", $"motivo IN ({SqlDosCodigosDeContrato.Lista<MotivoDoPreenchimento>()})");
            t.HasCheckConstraint("ck_preenchimentos_do_formulario_situacao", $"situacao IN ({SqlDosCodigosDeContrato.Lista<SituacaoDoPreenchimento>()})");
            t.HasCheckConstraint("ck_preenchimentos_do_formulario_recurso_e_prazo", $"motivo <> {SqlDosCodigosDeContrato.Literal(MotivoDoPreenchimento.Formulario)} OR (recurso_id IS NULL) = (prazo_de_recurso_id IS NULL)");
            t.HasCheckConstraint("ck_preenchimentos_do_formulario_envio", $"(situacao = {SqlDosCodigosDeContrato.Literal(SituacaoDoPreenchimento.Enviado)}) = (enviado_em IS NOT NULL) AND (prazo_encerrado_no_fim IS NULL OR situacao = {SqlDosCodigosDeContrato.Literal(SituacaoDoPreenchimento.Enviado)})");
        });
    }

    private static void ConfigurarIdentificacao(EntityTypeBuilder<PreenchimentoDoFormularioRecord> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Permite distinguir este preenchimento dos demais e associar suas respostas e documentos a ele.");
        b.Property(x => x.InscricaoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Inscrição à qual pertencem as informações preenchidas.");
        b.Property(x => x.FormularioCodigo).HasMaxLength(CodigoDoFormulario.TamanhoMaximo).HasComment("Código que aponta qual formulário do processo foi preenchido, quando houver.");
        b.Property(x => x.FaseChave).HasMaxLength(ChaveLocal.ComprimentoMaximo).IsRequired().HasComment("Nome-chave da fase no documento de configuração.");
        b.Property(x => x.VersaoConfiguracaoId).HasComment("Versão da configuração do processo usada no preenchimento, mantida após o envio.");
        b.Property(x => x.Motivo).HasMaxLength(21).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Indica por que as informações foram preenchidas, como formulário, correção ou importação.");
        b.Property(x => x.RecursoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Recurso ao qual o preenchimento está ligado, quando houver.");
        b.Property(x => x.PrazoDeRecursoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Prazo de recurso em que os documentos do preenchimento são enviados; vazio fora de recurso.");
        b.Property(x => x.PedidoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Pedido ao qual o preenchimento está ligado, quando houver.");
    }

    private static void ConfigurarEnvio(EntityTypeBuilder<PreenchimentoDoFormularioRecord> b)
    {
        b.Property(x => x.Situacao).HasMaxLength(8).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Indica se o preenchimento ainda é um rascunho ou já foi enviado.");
        b.Property(x => x.EnviadoEm).HasComment("Data e hora em que o preenchimento foi enviado; fica vazio enquanto é rascunho.");
        b.Property(x => x.EnviadoPor).HasMaxLength(255).HasComment("Conta da pessoa titular da inscrição registrada no envio, quando houver.");
        b.Property(x => x.PrazoEncerradoNoFim).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Fim do prazo já considerado no encerramento dos documentos deste preenchimento; vazio antes desse tratamento.");
        b.Property(x => x.CreatedAt).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Data e hora em que o preenchimento começou a ser guardado.");
        b.Property(x => x.UpdatedAt).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Data e hora da última atualização do preenchimento, quando houver.");
    }

    private static void ConfigurarConvocacao(EntityTypeBuilder<PreenchimentoDoFormularioRecord> b)
    {
        b.ToTable(t => t.HasCheckConstraint("ck_preenchimentos_do_formulario_convocacao", "num_nulls(convocacao_id, modalidade_codigo, modalidade_nome) IN (0, 3)"));
        b.Property(x => x.ConvocacaoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Convocação para a qual o formulário foi preenchido; vazio no preenchimento feito na inscrição.");
        b.Property(x => x.ModalidadeCodigo).ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasMaxLength(60).HasComment("Código da modalidade de vaga em que a pessoa foi convocada, copiado da convocação.");
        b.Property(x => x.ModalidadeNome).ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasMaxLength(200).HasComment("Nome da modalidade de vaga em que a pessoa foi convocada, copiado da convocação.");
    }

    private static void ConfigurarRelacionamentos(EntityTypeBuilder<PreenchimentoDoFormularioRecord> b)
    {
        b.HasOne<InscricaoRecord>().WithMany().HasForeignKey(x => x.InscricaoId)
            .HasConstraintName("fk_preenchimentos_do_formulario_inscricoes").OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => x.InscricaoId).HasDatabaseName("ix_preenchimentos_do_formulario_inscricao");
        b.HasIndex(x => new { x.InscricaoId, x.FormularioCodigo, x.RecursoId, x.ConvocacaoId }).IsUnique().AreNullsDistinct(false)
            .HasFilter($"motivo = {SqlDosCodigosDeContrato.Literal(MotivoDoPreenchimento.Formulario)}")
            .HasDatabaseName("ux_preenchimentos_do_formulario_formulario");
    }

    // O primeiro documento pode chegar antes do recurso: é por esta chave que a apresentação acha o identificador já reservado.
    private static void ConfigurarPrazoDeRecurso(EntityTypeBuilder<PreenchimentoDoFormularioRecord> b)
    {
        b.HasOne<PrazoDeRecurso>().WithMany().HasForeignKey(x => x.PrazoDeRecursoId)
            .HasConstraintName("fk_preenchimentos_do_formulario_prazos_de_recurso").OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.PrazoDeRecursoId).HasDatabaseName("ix_preenchimentos_do_formulario_prazo_de_recurso");
        b.HasIndex(x => new { x.InscricaoId, x.PrazoDeRecursoId }).IsUnique()
            .HasFilter("prazo_de_recurso_id IS NOT NULL")
            .HasDatabaseName(IDocumentosDoRecurso.ChaveDaInscricaoNoPrazo);
    }
}
