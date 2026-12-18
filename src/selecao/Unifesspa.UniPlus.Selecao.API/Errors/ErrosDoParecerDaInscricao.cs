namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

internal static class ErrosDoParecerDaInscricao
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(ParecerDaInscricaoErrorCodes.ResultadoDaDecisaoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, ParecerDaInscricaoErrorCodes.ResultadoDaDecisaoInvalido, "Resultado inválido")),
        new(ParecerDaInscricaoErrorCodes.SemInscricoes, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, ParecerDaInscricaoErrorCodes.SemInscricoes, "Nenhuma inscrição informada")),
        new(ParecerDaInscricaoErrorCodes.LoteAcimaDoLimite, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, ParecerDaInscricaoErrorCodes.LoteAcimaDoLimite, "Quantidade de inscrições acima do limite")),
        new(ParecerDaInscricaoErrorCodes.InscricoesRepetidas, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, ParecerDaInscricaoErrorCodes.InscricoesRepetidas, "Inscrição repetida no pedido")),
        new(ParecerDaInscricaoErrorCodes.IndeferimentoEmLote, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, ParecerDaInscricaoErrorCodes.IndeferimentoEmLote, "Indeferimento de uma inscrição por vez")),
        new(ParecerDaInscricaoErrorCodes.TextoNaoAdmitidoNoDeferimento, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, ParecerDaInscricaoErrorCodes.TextoNaoAdmitidoNoDeferimento, "Texto complementar não admitido")),
        new(ParecerDaInscricaoErrorCodes.TextoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, ParecerDaInscricaoErrorCodes.TextoInvalido, "Texto complementar inválido")),
        .. CondicoesEInscricoes(),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> CondicoesEInscricoes() =>
    [
        new(ParecerDaInscricaoErrorCodes.MotivoNaoInformado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, ParecerDaInscricaoErrorCodes.MotivoNaoInformado, "Motivo não informado")),
        new(ParecerDaInscricaoErrorCodes.MotivoNaoAceito, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, ParecerDaInscricaoErrorCodes.MotivoNaoAceito, "Motivo não aceito nesta fase")),
        new(ParecerDaInscricaoErrorCodes.MotivoComSentidoIncompativel, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, ParecerDaInscricaoErrorCodes.MotivoComSentidoIncompativel, "Motivo incompatível com o resultado")),
        new(ParecerDaInscricaoErrorCodes.InscricaoNaoDisponivel, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, ParecerDaInscricaoErrorCodes.InscricaoNaoDisponivel, "Inscrição indisponível")),
        new(ParecerDaInscricaoErrorCodes.DeferimentoSemSugestao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, ParecerDaInscricaoErrorCodes.DeferimentoSemSugestao, "Deferimento sem sugestão favorável")),
        new(ParecerDaInscricaoErrorCodes.ParecerRepetido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, ParecerDaInscricaoErrorCodes.ParecerRepetido, "Parecer já registrado")),
        new(ParecerDaInscricaoErrorCodes.ResultadoJaPublicado, new DomainErrorMapping(StatusCodes.Status409Conflict, ParecerDaInscricaoErrorCodes.ResultadoJaPublicado, "Resultado já publicado")),
        new(ParecerDaInscricaoErrorCodes.FaseAnteriorNaoConcluida, new DomainErrorMapping(StatusCodes.Status409Conflict, ParecerDaInscricaoErrorCodes.FaseAnteriorNaoConcluida, "Fase anterior não concluída")),
        new("uniplus.concorrencia.conflito", new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.concorrencia.conflito", "Conflito de concorrência", RetryableConflict: true)),
    ];
}
