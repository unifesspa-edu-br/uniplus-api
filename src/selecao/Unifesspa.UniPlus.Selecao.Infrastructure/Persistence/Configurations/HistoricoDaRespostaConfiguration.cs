namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class HistoricoDaRespostaConfiguration : IEntityTypeConfiguration<HistoricoDaResposta>
{
    public void Configure(EntityTypeBuilder<HistoricoDaResposta> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Sensivel);
        builder.ToTable("historicos_das_respostas", tabela =>
        {
            tabela.HasComment("Prova das mudanças em respostas enviadas, apenas por inserção. Sem chaves estrangeiras para que o registro sobreviva à remoção do que registra e não afete a aplicação.");
            tabela.HasCheckConstraint("ck_historicos_das_respostas_autoria", $"autoria IN ({SqlDosCodigosDeContrato.Lista<AutoriaDoHistorico>()}) AND (autoria = 'SISTEMA' OR (conta IS NOT NULL AND btrim(conta) <> ''))");
            tabela.HasCheckConstraint("ck_historicos_das_respostas_operacao", $"operacao IN ({SqlDosCodigosDeContrato.Lista<OperacaoDoHistoricoDaResposta>()})");
            tabela.HasCheckConstraint("ck_historicos_das_respostas_valor", "(operacao = 'GRAVADO' AND num_nonnulls(valor_json, valor_cifrado) = 1) OR (operacao = 'REMOVIDO' AND num_nonnulls(valor_json, valor_cifrado) = 0)");
        });
        builder.Property(x => x.InscricaoId).HasComment("Cópia do identificador da inscrição, sem chave estrangeira; permanece após a exclusão da inscrição.");
        builder.Property(x => x.PreenchimentoId).HasComment("Cópia do identificador do preenchimento registrado, sem chave estrangeira; permanece após sua exclusão.");
        builder.Property(x => x.OcorrenciaId).HasComment("Cópia do identificador da ocorrência do grupo, sem chave estrangeira; permanece após sua exclusão. Vazio quando não há ocorrência associada.");
        builder.Property(x => x.GrupoCodigo).HasComment("Código do grupo ao qual pertence a resposta ou o documento; vazio quando não associado a um grupo.");
        builder.Property(x => x.MembroId).HasComment("Cópia do identificador da pessoa do grupo, sem chave estrangeira; permanece após sua exclusão. Vazio quando não associado a uma pessoa do grupo.");
        builder.Property(x => x.RecursoId).HasComment("Cópia do identificador do recurso ao qual pertence o preenchimento, sem chave estrangeira; permanece após sua exclusão. Vazio fora de recurso.");
        builder.Property(x => x.RegistradoEm).HasComment("Instante UTC em que a ação foi registrada, obtido do relógio da aplicação (TimeProvider).");
        builder.Property(x => x.Posicao).HasComment("Posição do valor na resposta com múltiplos valores; vazia para resposta de valor único.");
        builder.Property(x => x.ValorCifrado).HasComment("Bytes cifrados copiados da resposta para manter números de documento protegidos; ausente na remoção ou quando há jsonb.");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever().HasComment("Identificador próprio do registro de histórico, mantido enquanto o histórico existir.");
        builder.Property(x => x.Conta).HasMaxLength(255).HasComment("Identificador da conta no login; obrigatório para pessoa candidata ou servidor e dispensado para sistema.");
        builder.Property(x => x.Autoria).HasMaxLength(16).IsRequired().HasComment("Quem realizou a ação: PESSOA_CANDIDATA é a pessoa candidata; SERVIDOR é um servidor; SISTEMA é uma rotina automática.");
        builder.Property(x => x.Operacao).HasMaxLength(8).IsRequired().HasComment("GRAVADO registra o valor enviado; REMOVIDO registra sua retirada.");
        builder.Property(x => x.FaseChave).IsRequired().HasComment("Chave da fase do processo à qual pertence o preenchimento registrado; identifica a fase mesmo após mudanças na configuração.");
        builder.HasIndex(x => new { x.InscricaoId, x.RegistradoEm }).HasDatabaseName("ix_historicos_das_respostas_inscricao_data");
        builder.Property(x => x.DadoCodigo).IsRequired().HasComment("Código do dado definido no formulário que identifica a pergunta respondida, copiado ao registrar a ação. No aceite de termo, é o código do termo no formulário.");
        builder.Property(x => x.ValorJson).HasColumnType("jsonb").HasComment("Valor em jsonb para preservar a estrutura da resposta não cifrada; ausente na remoção ou quando cifrado. No aceite de termo, guarda a versão aceita (versaoId) e o SHA-256 dela (hashVersao).");
        builder.Property(x => x.Origem).HasMaxLength(9).HasComment("Como a resposta foi obtida no envio: INFORMADA pela pessoa candidata ou CALCULADA pelo sistema a partir de outra resposta.");
        builder.Property(x => x.Tipo).HasMaxLength(10).HasComment("Tipo do valor copiado da resposta no envio: SIM_OU_NAO, NUMERO, OPCAO, TEXTO, DATA, ENDERECO ou MUNICIPIO. ACEITE registra o aceite de um termo e só existe no histórico.");
    }
}
