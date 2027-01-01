namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os dados de uma sessão na ordem do pedido.</summary>
/// <param name="Sessao">A sessão a conferir.</param>
/// <param name="Pedidas">Os registros pedidos e suas recusas.</param>
/// <param name="Lidas">Os dados lidos para a conferência.</param>
/// <param name="Instante">O instante da conferência.</param>
public sealed record PresencasDeUmaSessao(SessaoAgendada Sessao, PresencasPedidas Pedidas, PresencasLidas Lidas, DateTimeOffset Instante)
{
    /// <summary>Posição original da sessão no pedido, quando há sessões sem identificador.</summary>
    public int? PosicaoNoPedido { get; init; }
}

/// <summary>Confere os registros de várias sessões com uma justificativa para o pedido inteiro.</summary>
public static class ConferenciaDeVariasSessoes
{
    /// <summary>Devolve as presenças de todas as sessões ou todas as recusas encontradas.</summary>
    /// <param name="sessoes">As sessões que puderam ser lidas.</param>
    /// <param name="justificativaInformada">Se o pedido traz justificativa.</param>
    /// <param name="pedidoInteiro">Falso quando alguma sessão do pedido não pôde ser lida; aí não se sabe se a justificativa sobra.</param>
    public static Result<IReadOnlyList<PresencasConferidas>> Conferir(IReadOnlyList<PresencasDeUmaSessao> sessoes, bool justificativaInformada, bool pedidoInteiro = true)
    {
        ArgumentNullException.ThrowIfNull(sessoes);
        ConferenciaDasPresencas[] conferencias = [.. sessoes.Select(static sessao => sessao.Sessao.PrepararConferencia(
            sessao.Pedidas, sessao.Lidas, JanelaDeTempo.EmUtc(sessao.Instante)!.Value))];
        FieldError[] recusas = [.. sessoes.SelectMany((sessao, posicao) => RecusasDaSessao(sessao, conferencias[posicao], posicao)),
            .. ConferenciaDasPresencas.DaJustificativa(conferencias, justificativaInformada, pedidoInteiro)];
        return recusas.Length > 0 ? Result<IReadOnlyList<PresencasConferidas>>.ValidationFailure(recusas)
            : Result<IReadOnlyList<PresencasConferidas>>.Success([.. sessoes.Select((sessao, posicao) =>
                new PresencasConferidas(sessao.Sessao, conferencias[posicao].Aceitas(), JanelaDeTempo.EmUtc(sessao.Instante)!.Value))]);
    }

    private static IEnumerable<FieldError> RecusasDaSessao(PresencasDeUmaSessao sessao, ConferenciaDasPresencas conferencia, int posicao) =>
        sessao.Sessao.RecusasDaPresenca(sessao.Lidas, JanelaDeTempo.EmUtc(sessao.Instante)!.Value)
            .Concat(sessao.Pedidas.Recusas).Concat(conferencia.Recusas())
            .Select(recusa => recusa.NoCaminhoDoItem($"sessoes[{sessao.PosicaoNoPedido ?? posicao}]"));
}
