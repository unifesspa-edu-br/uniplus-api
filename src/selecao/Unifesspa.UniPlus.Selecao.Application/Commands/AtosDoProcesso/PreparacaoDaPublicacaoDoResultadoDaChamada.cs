namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Prepara, sem escrever, a publicação do resultado preliminar de uma chamada. O resultado que não existe e o que já foi publicado encerram
/// o pedido sozinhos; as demais recusas saem juntas, primeiro o que falta para o resultado e depois o que há de errado no pedido.
/// </summary>
public sealed class PreparacaoDaPublicacaoDoResultadoDaChamada(
    ConferenciaDoPedidoDoAto pedidos, LocalizacaoDaChamada localizacao, LeituraDosCiclosDosItens leituraDosCiclos,
    ConferenciaDoResultadoAPublicar conferencia, ConferenciaDaListaDaChamada listas)
{
    /// <param name="pedido">O pedido como a pessoa o enviou.</param>
    /// <param name="faseId">A fase da versão vigente em que o acesso foi decidido.</param>
    /// <param name="cancellationToken">Cancela as leituras.</param>
    internal async Task<Result<AtoAPublicar>> PrepararAsync(
        PublicarResultadoPreliminarDaChamadaCommand pedido, Guid faseId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        PedidoDoAtoConferido conferido = await pedidos.ConferirAsync(pedido, [], faseId, cancellationToken).ConfigureAwait(false);

        // Sem o instante ou com o processo recusado, nenhuma outra leitura corre, e a reunião devolve as causas que já existem.
        return conferido.Estado is { } estado
            ? await DaChamadaAsync(pedido, faseId, conferido, estado.Instante, cancellationToken).ConfigureAwait(false)
            : conferido.Reunir([], [], static () => throw new InvalidOperationException("O pedido sem estado conferido não monta ato."));
    }

    private async Task<Result<AtoAPublicar>> DaChamadaAsync(PublicarResultadoPreliminarDaChamadaCommand pedido, Guid faseId,
        PedidoDoAtoConferido conferido, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        Result<ChamadaLocalizada> chamada = await localizacao.LocalizarAsync(
            pedido.ProcessoSeletivoId, faseId, pedido.ChamadaId, pedido.ProdutoId, instante.Instante, cancellationToken).ConfigureAwait(false);
        if (chamada.IsFailure) return Result<AtoAPublicar>.Failure(chamada.Error!);
        Result naoPublicado = await ConferirNaoPublicadoAsync(chamada.Value!, cancellationToken).ConfigureAwait(false);
        if (naoPublicado.IsFailure) return Result<AtoAPublicar>.Failure(naoPublicado.Error!);
        Result<ResultadoDaChamadaConferido> resultado = await conferencia
            .ConferirAsync(chamada.Value!, pedido.PoliticaDeDivulgacaoConfirmada, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure) return Result<AtoAPublicar>.Failure(resultado.Error!);

        // Com envio, encaminhamento ou análise por concluir, a lista não pode estar atual: sai só a causa.
        ListaDoResultadoConferida lista = resultado.Value!.Impedimentos.Count > 0
            ? ListaDoResultadoConferida.Nenhuma
            : await listas.ConferirAsync(pedido, chamada.Value!, instante.Instante, cancellationToken).ConfigureAwait(false);
        return Reunir(conferido, chamada.Value!, resultado.Value!, lista);
    }

    private async Task<Result> ConferirNaoPublicadoAsync(ChamadaLocalizada chamada, CancellationToken cancellationToken)
    {
        Result<CiclosDosItensDoEdital> ciclos = await leituraDosCiclos
            .LerAsync(chamada.Origem.ProcessoId, chamada.Origem.NumeroDaVersaoVigente, cancellationToken).ConfigureAwait(false);
        if (ciclos.IsFailure) return Result.Failure(ciclos.Error!);

        return chamada.Item.JaPublicado(ciclos.Value!, chamada.Chamada.ChamadaId) is { } publicado
            ? Result.Failure(publicado)
            : Result.Success();
    }

    private static Result<AtoAPublicar> Reunir(
        PedidoDoAtoConferido pedido, ChamadaLocalizada chamada, ResultadoDaChamadaConferido resultado, ListaDoResultadoConferida lista) =>
        (pedido with { Impedimentos = resultado.Impedimentos }).Reunir(
            resultado.DoItem, [.. lista.Recusas, .. resultado.DaPolitica],
            () => lista.Em(pedido.Ato(resultado.Tipo!, Publicacao(chamada), resultado.ContaId) with
            {
                Prazo = resultado.Prazo,
                Orgao = chamada.Origem.SiglaDaUnidade,
                Resultados = resultado.Resultados,
                SemEnvio = resultado.SemEnvio,
            }));

    // Só se chega aqui sem publicação anterior nesta chamada: é sempre o primeiro ciclo dela.
    private static PublicacaoDoItemDoEdital Publicacao(ChamadaLocalizada chamada) => PublicacaoDoItemDoEdital.Original(
        chamada.Item.Identidade, PublicacaoDoItemDoEdital.PrimeiroCiclo,
        contexto: new ContextoDaPublicacao(chamada.Chamada.ChamadaId, chamada.Versao.Congelada.Id));
}
