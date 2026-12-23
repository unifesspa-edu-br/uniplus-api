namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>As recusas de consultar um julgamento de recurso, votar, encerrar a votação, devolver a proposta e decidir.</summary>
internal static class ErrosDoJulgamentoDeRecurso
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(JulgamentoDeRecursoErrorCodes.JulgamentoNaoEncontrado, new DomainErrorMapping(StatusCodes.Status404NotFound, JulgamentoDeRecursoErrorCodes.JulgamentoNaoEncontrado, "Julgamento não encontrado")),
        new(JulgamentoDeRecursoErrorCodes.DeliberacaoNaoSuportada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.DeliberacaoNaoSuportada, "Forma de decisão ainda não disponível")),
        new(JulgamentoDeRecursoErrorCodes.ImpedidoDeJulgar, new DomainErrorMapping(StatusCodes.Status403Forbidden, JulgamentoDeRecursoErrorCodes.ImpedidoDeJulgar, "Impedimento para julgar")),
        new(JulgamentoDeRecursoErrorCodes.PrazoEmCurso, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.PrazoEmCurso, "Prazo de recurso em curso")),
        new(JulgamentoDeRecursoErrorCodes.DesignacaoIncompleta, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.DesignacaoIncompleta, "Banca incompleta")),
        new(JulgamentoDeRecursoErrorCodes.JulgamentoConcluido, new DomainErrorMapping(StatusCodes.Status409Conflict, JulgamentoDeRecursoErrorCodes.JulgamentoConcluido, "Julgamento já decidido")),
        new(JulgamentoDeRecursoErrorCodes.VotoSemProposta, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.VotoSemProposta, "Julgamento sem proposta")),
        new(JulgamentoDeRecursoErrorCodes.PropostaMudou, new DomainErrorMapping(StatusCodes.Status409Conflict, JulgamentoDeRecursoErrorCodes.PropostaMudou, "A proposta mudou")),
        new(JulgamentoDeRecursoErrorCodes.VotacaoEncerrada, new DomainErrorMapping(StatusCodes.Status409Conflict, JulgamentoDeRecursoErrorCodes.VotacaoEncerrada, "Votação encerrada")),
        .. DoVoto(),
        .. DoEncerramento(),
        .. DaDecisao(),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DoVoto() =>
    [
        new(JulgamentoDeRecursoErrorCodes.SentidoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.SentidoInvalido, "Voto inválido")),
        new(JulgamentoDeRecursoErrorCodes.SemLugarNaVotacao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.SemLugarNaVotacao, "Sem lugar na votação")),
        new(JulgamentoDeRecursoErrorCodes.LugarJaVotou, new DomainErrorMapping(StatusCodes.Status409Conflict, JulgamentoDeRecursoErrorCodes.LugarJaVotou, "Voto já registrado")),
        new(JulgamentoDeRecursoErrorCodes.VotoRepetido, new DomainErrorMapping(StatusCodes.Status409Conflict, JulgamentoDeRecursoErrorCodes.VotoRepetido, "Voto repetido")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DoEncerramento() =>
    [
        new(JulgamentoDeRecursoErrorCodes.QuorumNaoAtingido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.QuorumNaoAtingido, "Quórum não atingido")),
        new(JulgamentoDeRecursoErrorCodes.PresidenteSemVoto, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.PresidenteSemVoto, "Falta o voto da presidência")),
        new(JulgamentoDeRecursoErrorCodes.VotacaoSemMaioria, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.VotacaoSemMaioria, "Votação sem maioria")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaDecisao() =>
    [
        new(JulgamentoDeRecursoErrorCodes.VotacaoEmCurso, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.VotacaoEmCurso, "Votação ainda aberta")),
        new(JulgamentoDeRecursoErrorCodes.DeferimentoSemMelhora, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.DeferimentoSemMelhora, "Proposta que não melhora o resultado")),
        new(JulgamentoDeRecursoErrorCodes.MotivoNaoInformado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.MotivoNaoInformado, "Motivo não informado")),
        new(JulgamentoDeRecursoErrorCodes.MotivoNaoAceito, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.MotivoNaoAceito, "Motivo não aceito")),
        new(JulgamentoDeRecursoErrorCodes.MotivoIncoerente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.MotivoIncoerente, "Motivo incompatível com o resultado")),
        new(JulgamentoDeRecursoErrorCodes.JustificativaInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.JustificativaInvalida, "Justificativa inválida")),
    ];
}
