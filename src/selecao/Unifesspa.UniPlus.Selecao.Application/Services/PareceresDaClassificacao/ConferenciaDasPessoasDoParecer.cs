namespace Unifesspa.UniPlus.Selecao.Application.Services.PareceresDaClassificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record PessoasConferidas(IReadOnlyDictionary<Guid, ParecerVigenteDaClassificacao> Vigentes, IReadOnlyList<FieldError> Recusas);

/// <summary>
/// Confere cada inscrição do pedido contra o que o cálculo concluiu sobre ela e contra o parecer que ela já tem. As recusas apontam a
/// posição no pedido, sem identificar a pessoa.
/// </summary>
internal sealed class ConferenciaDasPessoasDoParecer(IPareceresDaClassificacaoRepository pareceres, ComparacaoDoParecerDaClassificacao comparacao)
{
    /// <param name="calculo">O cálculo, só com as inscrições do pedido que a banca alcança.</param>
    /// <param name="sentidoDoMotivo">Nulo quando o motivo foi recusado: então não se confere se ele combina com o resultado.</param>
    internal async Task<PessoasConferidas> ConferirAsync(
        PedidoDoParecer pedido, CalculoDaClassificacao calculo, SentidoDoMotivo? sentidoDoMotivo, CancellationToken ct)
    {
        Dictionary<Guid, SentidoDoMotivo> sentidos = calculo.Inscricoes.ToDictionary(static i => i.InscricaoId, static i => i.Sentido);
        IReadOnlyDictionary<Guid, ParecerVigenteDaClassificacao> vigentes = await pareceres.ObterVigentesAsync(calculo.OcorrenciaDoItem(), sentidos.Keys, ct).ConfigureAwait(false);
        IReadOnlySet<Guid> repetidas = await comparacao.RepetidasAsync(pedido, calculo, vigentes.Values, ct).ConfigureAwait(false);
        return new(vigentes,
        [
            .. Apontar(pedido, id => !sentidos.ContainsKey(id),
                ErrosDeParecerDaInscricao.InscricaoNaoDisponivel),
            .. Apontar(pedido, id => sentidoDoMotivo is { } doMotivo && sentidos.TryGetValue(id, out SentidoDoMotivo sentido) && sentido != doMotivo,
                new(ParecerDaInscricaoErrorCodes.MotivoComSentidoIncompativel, "O motivo escolhido não combina com o resultado calculado da inscrição.")),
            .. pedido.RecusaDasCausas(calculo) is { } causasDiferentes ? new[] { causasDiferentes } : [],
            .. Apontar(pedido, repetidas.Contains, new(ParecerDaInscricaoErrorCodes.ParecerRepetido, "A inscrição já tem este parecer, com o mesmo conteúdo.")),
        ]);
    }

    // A inscrição repetida no pedido já tem recusa própria; as outras apontam só a primeira posição dela.
    private static IEnumerable<FieldError> Apontar(PedidoDoParecer pedido, Func<Guid, bool> recusada, DomainError erro) =>
        pedido.Inscricoes.Ids.Select(static (id, posicao) => (Id: id, Posicao: posicao)).DistinctBy(static pedida => pedida.Id)
            .Where(pedida => recusada(pedida.Id))
            .Select(pedida => new FieldError($"inscricaoIds[{pedida.Posicao}]", erro));
}
