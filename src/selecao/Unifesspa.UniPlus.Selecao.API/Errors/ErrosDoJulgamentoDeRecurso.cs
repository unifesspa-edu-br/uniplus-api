namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>
/// As recusas de listar e consultar os julgamentos de recurso, assumir, atribuir, votar, encerrar a votação, devolver a proposta
/// e decidir. As do voto e da contagem que a votação da avaliação também faz são registradas em <see cref="ErrosDaVotacaoDaBanca"/>.
/// </summary>
internal static class ErrosDoJulgamentoDeRecurso
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        .. DaConsulta(),
        new(JulgamentoDeRecursoErrorCodes.DeliberacaoNaoSuportada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.DeliberacaoNaoSuportada, "Forma de decisão ainda não disponível")),
        new(JulgamentoDeRecursoErrorCodes.BancaSemVotacao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.BancaSemVotacao, "Banca sem votação")),
        new(JulgamentoDeRecursoErrorCodes.PrazoEmCurso, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.PrazoEmCurso, "Prazo de recurso em curso")),
        new(JulgamentoDeRecursoErrorCodes.ReexamePendente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.ReexamePendente, "Reexame de documento pendente")),
        new(JulgamentoDeRecursoErrorCodes.JulgamentoConcluido, new DomainErrorMapping(StatusCodes.Status409Conflict, JulgamentoDeRecursoErrorCodes.JulgamentoConcluido, "Julgamento já decidido")),
        new(JulgamentoDeRecursoErrorCodes.VotoSemProposta, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.VotoSemProposta, "Julgamento sem proposta")),
        new(JulgamentoDeRecursoErrorCodes.PropostaMudou, new DomainErrorMapping(StatusCodes.Status409Conflict, JulgamentoDeRecursoErrorCodes.PropostaMudou, "A proposta mudou")),
        new(JulgamentoDeRecursoErrorCodes.VotacaoEncerrada, new DomainErrorMapping(StatusCodes.Status409Conflict, JulgamentoDeRecursoErrorCodes.VotacaoEncerrada, "Votação encerrada")),
        new(JulgamentoDeRecursoErrorCodes.VotacaoSemMaioria, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.VotacaoSemMaioria, "Votação sem resultado")),
        .. DaDecisao(),
        .. DeQuemJulga(),
        .. DasNotas(),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DeQuemJulga() => [.. DoEncaminhamento(), .. DaAtribuicao()];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaConsulta() =>
    [
        new(JulgamentoDeRecursoErrorCodes.JulgamentoNaoEncontrado, new DomainErrorMapping(StatusCodes.Status404NotFound, JulgamentoDeRecursoErrorCodes.JulgamentoNaoEncontrado, "Julgamento não encontrado")),
        new(JulgamentoDeRecursoErrorCodes.FiltroDeSituacaoInvalido, new DomainErrorMapping(StatusCodes.Status400BadRequest, JulgamentoDeRecursoErrorCodes.FiltroDeSituacaoInvalido, "Situação do filtro inválida")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DasNotas() =>
    [
        .. new[] { JulgamentoDeRecursoErrorCodes.PropostaNaoAceitaNota, JulgamentoDeRecursoErrorCodes.NotaDeEdicaoNaoIndicada,
            JulgamentoDeRecursoErrorCodes.NotaDeAreaInvalida, JulgamentoDeRecursoErrorCodes.NotaInvalida,
            JulgamentoDeRecursoErrorCodes.NotaComSituacaoInvalida, JulgamentoDeRecursoErrorCodes.NotaDeProvaAusente,
            JulgamentoDeRecursoErrorCodes.NotaRepetida, JulgamentoDeRecursoErrorCodes.AvaliacaoSemCincoAreas,
            JulgamentoDeRecursoErrorCodes.LinhasEliminadasNoCurso, JulgamentoDeRecursoErrorCodes.ConflitoDoInep }
            .Select(codigo => new KeyValuePair<string, DomainErrorMapping>(codigo, new(StatusCodes.Status422UnprocessableEntity, codigo, "Proposta inválida"))),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DoEncaminhamento() =>
    [
        new(JulgamentoDeRecursoErrorCodes.JaEncaminhado, new DomainErrorMapping(StatusCodes.Status409Conflict, JulgamentoDeRecursoErrorCodes.JaEncaminhado, "O recurso já tem banca")),
        new(JulgamentoDeRecursoErrorCodes.AnaliseManual, new DomainErrorMapping(StatusCodes.Status409Conflict, JulgamentoDeRecursoErrorCodes.AnaliseManual, "A unidade indica a banca nesta análise")),
        new(JulgamentoDeRecursoErrorCodes.AnaliseAutomatica, new DomainErrorMapping(StatusCodes.Status409Conflict, JulgamentoDeRecursoErrorCodes.AnaliseAutomatica, "O sistema escolhe a banca nesta análise")),
        new(JulgamentoDeRecursoErrorCodes.BancaEncerrada, new DomainErrorMapping(StatusCodes.Status409Conflict, JulgamentoDeRecursoErrorCodes.BancaEncerrada, "A banca indicada foi encerrada")),
        new(JulgamentoDeRecursoErrorCodes.SemBancaApta, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.SemBancaApta, "Nenhuma banca pode julgar o recurso")),
        new(JulgamentoDeRecursoErrorCodes.DestinoNaoDefinido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.DestinoNaoDefinido, "O recurso ainda não tem banca definida")),
        new(JulgamentoDeRecursoErrorCodes.BancaNaoApta, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.BancaNaoApta, "A banca indicada não pode julgar o recurso")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaDecisao() =>
    [
        new(JulgamentoDeRecursoErrorCodes.VotacaoEmCurso, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.VotacaoEmCurso, "Votação ainda aberta")),
        new(JulgamentoDeRecursoErrorCodes.DeferimentoSemMelhora, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.DeferimentoSemMelhora, "Proposta que não melhora o resultado")),
        new(JulgamentoDeRecursoErrorCodes.MotivoNaoInformado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.MotivoNaoInformado, "Motivo não informado")),
        new(JulgamentoDeRecursoErrorCodes.MotivoNaoAceito, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.MotivoNaoAceito, "Motivo não aceito")),
        new(JulgamentoDeRecursoErrorCodes.MotivoDeFaltaDeEnvioIndisponivel, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.MotivoDeFaltaDeEnvioIndisponivel, "Motivo de falta de envio indisponível")),
        new(JulgamentoDeRecursoErrorCodes.SentidoDivergeDoMotivo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.SentidoDivergeDoMotivo, "Sentido diverge do motivo")),
        new(JulgamentoDeRecursoErrorCodes.MotivoIncoerente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.MotivoIncoerente, "Motivo incompatível com o resultado")),
        new(JulgamentoDeRecursoErrorCodes.JustificativaInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.JustificativaInvalida, "Justificativa inválida")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaAtribuicao() =>
    [
        new(JulgamentoDeRecursoErrorCodes.NaoEstaComVoce, new DomainErrorMapping(StatusCodes.Status409Conflict, JulgamentoDeRecursoErrorCodes.NaoEstaComVoce, "Recurso não está com você")),
        new(JulgamentoDeRecursoErrorCodes.NaoPermiteAssumir, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.NaoPermiteAssumir, "Banca sem escolha de recurso")),
        new(JulgamentoDeRecursoErrorCodes.JaAtribuido, new DomainErrorMapping(StatusCodes.Status409Conflict, JulgamentoDeRecursoErrorCodes.JaAtribuido, "Recurso já atribuído")),
        new(JulgamentoDeRecursoErrorCodes.RedesignacaoNaoPermitida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.RedesignacaoNaoPermitida, "Redesignação não permitida")),
        new(JulgamentoDeRecursoErrorCodes.ExigeOutroAvaliador, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.ExigeOutroAvaliador, "Exige outro avaliador")),
        new(JulgamentoDeRecursoErrorCodes.AtribuicaoMudou, new DomainErrorMapping(StatusCodes.Status409Conflict, JulgamentoDeRecursoErrorCodes.AtribuicaoMudou, "A atribuição mudou")),
        new(JulgamentoDeRecursoErrorCodes.BancaComVotacao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, JulgamentoDeRecursoErrorCodes.BancaComVotacao, "Banca com votação")),
    ];
}
