namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class HistoricoDoDocumentoConfiguration : IEntityTypeConfiguration<HistoricoDoDocumento>
{
    public void Configure(EntityTypeBuilder<HistoricoDoDocumento> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Sensivel);
        builder.ToTable("historicos_dos_documentos", tabela =>
        {
            tabela.HasComment("Prova das mudanças em documentos enviados, apenas por inserção. Sem chaves estrangeiras para que o registro sobreviva à remoção do que registra e não afete a aplicação.");
            tabela.HasCheckConstraint("ck_historicos_dos_documentos_autoria", $"autoria IN ({SqlDosCodigosDeContrato.Lista<AutoriaDoHistorico>()}) AND (autoria = 'SISTEMA' OR (conta IS NOT NULL AND btrim(conta) <> ''))");
            tabela.HasCheckConstraint("ck_historicos_dos_documentos_operacao", $"operacao IN ({SqlDosCodigosDeContrato.Lista<OperacaoDoHistoricoDoDocumento>()})");
        });
        builder.Property(x => x.InscricaoId).HasComment("Cópia do identificador da inscrição, sem chave estrangeira; permanece após a exclusão da inscrição.");
        builder.Property(x => x.PreenchimentoId).HasComment("Cópia do identificador do preenchimento registrado, sem chave estrangeira; permanece após sua exclusão.");
        builder.Property(x => x.OcorrenciaId).HasComment("Cópia do identificador da ocorrência do grupo, sem chave estrangeira; permanece após sua exclusão. Vazio quando não há ocorrência associada.");
        builder.Property(x => x.GrupoCodigo).HasComment("Código do grupo ao qual pertence a resposta ou o documento; vazio quando não associado a um grupo.");
        builder.Property(x => x.MembroId).HasComment("Cópia do identificador da pessoa do grupo, sem chave estrangeira; permanece após sua exclusão. Vazio quando não associado a uma pessoa do grupo.");
        builder.Property(x => x.RecursoId).HasComment("Cópia do identificador do recurso ao qual pertence o preenchimento, sem chave estrangeira; permanece após sua exclusão. Vazio fora de recurso.");
        builder.Property(x => x.RegistradoEm).HasComment("Instante UTC em que a ação foi registrada, obtido do relógio da aplicação (TimeProvider).");
        builder.Property(x => x.DocumentoId).HasComment("Cópia do identificador do documento registrado, sem chave estrangeira; permanece após sua exclusão.");
        builder.Property(x => x.ArquivoId).HasComment("Cópia do identificador do arquivo registrado, sem chave estrangeira; permanece após sua exclusão.");
        builder.Property(x => x.ExigenciaId).HasComment("Cópia do identificador da exigência de origem do documento, sem chave estrangeira; permanece após sua exclusão.");
        builder.Property(x => x.TamanhoBytes).HasComment("Tamanho em bytes copiado do arquivo ao registrar a ação; zero quando o tamanho ainda não estava disponível.");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever().HasComment("Identificador próprio do registro de histórico, mantido enquanto o histórico existir.");
        builder.Property(x => x.Conta).HasMaxLength(255).HasComment("Identificador da conta no login; obrigatório para pessoa candidata ou servidor e dispensado para sistema.");
        builder.Property(x => x.Autoria).HasMaxLength(16).IsRequired().HasComment("Quem realizou a ação: PESSOA_CANDIDATA é a pessoa candidata; SERVIDOR é um servidor; SISTEMA é uma rotina automática.");
        builder.Property(x => x.Operacao).HasMaxLength(17).IsRequired().HasComment("Ação registrada: ENVIADO inclui o arquivo no envio; SUBSTITUIDO troca o arquivo; REMOVIDO o retira do envio; ARQUIVO_ELIMINADO registra sua eliminação.");
        builder.Property(x => x.FaseChave).IsRequired().HasComment("Chave da fase do processo à qual pertence o preenchimento registrado; identifica a fase mesmo após mudanças na configuração.");
        builder.HasIndex(x => new { x.InscricaoId, x.RegistradoEm }).HasDatabaseName("ix_historicos_dos_documentos_inscricao_data");
        builder.Property(x => x.TipoDocumentoCodigo).HasMaxLength(TamanhosMaximosDosDocumentos.CodigoDoTipo).IsRequired().HasComment("Código do tipo copiado do documento ao registrar a ação, para identificá-lo mesmo após mudanças na exigência.");
        builder.Property(x => x.NomeDoDocumento).HasMaxLength(TamanhosMaximosDosDocumentos.NomeDoTipo).IsRequired().HasComment("Nome do tipo copiado do documento ao registrar a ação; o documento o recebeu da exigência na criação.");
        builder.Property(x => x.Formato).HasMaxLength(4).HasComment("Formato copiado do arquivo ao registrar a ação, conforme informado no início do envio.");
        builder.Property(x => x.HashSha256).HasMaxLength(64).HasComment("Hash SHA-256 do conteúdo copiado do arquivo após a verificação; vazio quando ainda não disponível.");
    }
}
