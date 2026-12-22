namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812:Avoid uninstantiated internal classes",
    Justification = "Instanciada via EF Core ModelBuilder.ApplyConfigurationsFromAssembly por reflection.")]
internal sealed class InscricaoRecordConfiguration : IEntityTypeConfiguration<InscricaoRecord>
{
    public void Configure(EntityTypeBuilder<InscricaoRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        builder.ToTable("inscricoes", t =>
        {
            t.HasCheckConstraint("ck_inscricoes_situacao", $"situacao IN ({SqlDosCodigosDeContrato.Lista<SituacaoInscricao>()})");
            t.HasComment(
            "A inscrição de um candidato num processo seletivo — uma por CPF e " +
            "processo. As respostas ficam em respostas_da_inscricao e nas tabelas vizinhas.");
        });

        builder.HasKey(i => i.Id);
        builder.HasAlternateKey(i => new { i.Id, i.ProcessoSeletivoId }).HasName("uq_inscricoes_id_processo");

        builder.Property(i => i.Id)
            .ClassificaComo(ClassificacaoDeProtecao.Publico)
            .ValueGeneratedNever();

        builder.Property(i => i.ProcessoSeletivoId)
            .HasComment("O processo seletivo desta inscrição.");

        // Índice cego (HMAC) — determinístico por construção, nunca decifrado para buscar ou
        // garantir unicidade (ADR-0121, emenda de 2026-10-10).
        builder.Property(i => i.CpfIndice)
            .ClassificaComo(ClassificacaoDeProtecao.Identificador)
            .HasColumnType("bytea")
            .IsRequired()
            .HasComment("Índice cego (HMAC-SHA256) do CPF — sustenta a busca pelo dono e o índice único por processo, sem decifrar a tabela.");

        builder.Property(i => i.ContaId)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasMaxLength(255)
            .IsRequired()
            .HasComment("A conta do token de quem iniciou a inscrição — nunca troca de dono.");

        builder.Property(i => i.EmissorToken)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasMaxLength(500)
            .IsRequired()
            .HasComment("O emissor (issuer) do token de quem iniciou a inscrição.");

        builder.Property(i => i.Situacao)
            .ClassificaComo(ClassificacaoDeProtecao.Publico)
            .HasMaxLength(9)
            .IsRequired()
            .HasComment("Situação da inscrição.");

        builder.Property(i => i.VersaoFormularioId)
            .HasComment("A versão do formulário da inscrição (UNI-REQ-0084): a divulgada que o rascunho adotou por último; o primeiro envio a congela.");

        // A identificação útil da inscrição (curso da primeira e da segunda opção) é dado público.
        builder.Property(i => i.OfertaCursoId).ClassificaComo(ClassificacaoDeProtecao.Publico);
        builder.Property(i => i.OfertaCursoSegundaOpcaoId).ClassificaComo(ClassificacaoDeProtecao.Publico);
        builder.Property(i => i.OfertaCursoListaDeEsperaId).ClassificaComo(ClassificacaoDeProtecao.Publico)
            .HasComment("Oferta escolhida para a lista de espera; nulo indica que a pessoa não participa.");

        builder.Property(i => i.NumeroInscricao)
            .HasMaxLength(20)
            .HasComment("Gerado na primeira submissão (sequência do banco, formatada); nulo em rascunho.");

        builder.Property(i => i.CanceladaEm)
            .HasComment("O instante em que o candidato cancelou a inscrição enviada; nulo se não foi cancelada.");

        builder.Property(i => i.CanceladaPor)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasMaxLength(255)
            .HasComment("A conta do token de quem cancelou; nulo se não foi cancelada.");

        builder.Property(i => i.MotivoDoCancelamento)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasMaxLength(Domain.ValueObjects.CancelamentoDaInscricao.TamanhoMaximoDoMotivoDoCancelamento)
            .HasComment("O motivo do cancelamento; 'a pedido do candidato' quando o candidato não o disse. Nulo se não foi cancelada.");

        // Token de concorrência (ADR-0119): a checagem em memória de Inscricao.ConferirPrecondicao
        // devolve 412 limpo quando já basta; isto cobre a corrida que ela sozinha não pega — duas
        // gravações que leram a mesma revisão não passam as duas no UPDATE.
        builder.Property(i => i.Revisao)
            .IsConcurrencyToken()
            .IsRequired();

        builder.Property(i => i.CreatedAt).IsRequired();
        builder.Property(i => i.UpdatedAt);

        // Uma inscrição ATIVA por CPF e processo: a cancelada fica fora do índice, e o candidato se
        // inscreve de novo. Dois "iniciar" simultâneos do mesmo CPF no mesmo processo: um insere, o outro colide
        // aqui — InscricaoRepository.AdicionarAsync não traduz a violação (sem catch, de propósito,
        // ver o teste de colisão); é o handler de "iniciar" que, ao capturar a exceção, decide
        // devolver a inscrição existente em vez de um 500. Nunca duas ativas para o mesmo candidato.
        builder.HasIndex(i => new { i.ProcessoSeletivoId, i.CpfIndice })
            .IsUnique()
            .HasFilter($"situacao <> {SqlDosCodigosDeContrato.Literal(SituacaoInscricao.Cancelada)}")
            .HasDatabaseName("ux_inscricoes_processo_cpf_indice");

        // "Minhas inscrições" busca por CPF em qualquer processo — o índice
        // composto acima não serve essa consulta, porque não filtra por ProcessoSeletivoId.
        builder.HasIndex(i => i.CpfIndice)
            .HasDatabaseName("ix_inscricoes_cpf_indice");

        // O impedimento do servidor inscrito pergunta, em toda decisão de acesso ao processo, se a pessoa tem nele uma
        // inscrição enviada: processo e identidade do candidato, sem o CPF.
        builder.HasIndex(i => new { i.ProcessoSeletivoId, i.ContaId })
            .HasDatabaseName("ix_inscricoes_processo_conta_id");
    }
}
