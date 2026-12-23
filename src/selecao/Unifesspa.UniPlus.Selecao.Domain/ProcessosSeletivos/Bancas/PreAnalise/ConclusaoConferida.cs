namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>O que quem avalia leva ao concluir: a conferência inteira, os pedidos de reenvio e o parecer preliminar.</summary>
/// <param name="Pedidos">Nulo quando não informados, o que se recusa: a conclusão apaga os que só estão no rascunho.</param>
public sealed record ConclusaoInformada(IReadOnlyList<MarcacaoInformada> Marcacoes, IReadOnlyList<PedidoInformado>? Pedidos,
    ParecerPreliminarInformado? ParecerPreliminar)
{
    public override string ToString() => nameof(ConclusaoInformada);
}

/// <summary>A conclusão aceita.</summary>
/// <param name="Marcacoes">A resposta de cada item da lista de conferência.</param>
/// <param name="Pedidos">Os pedidos que chegam à pessoa.</param>
/// <param name="NaoEntregues">Os de formulário com o prazo encerrado, que ela não teria como atender.</param>
/// <param name="ParecerPreliminar">O parecer preliminar, quando registrado.</param>
public sealed record ConclusaoConferida(IReadOnlyList<MarcacaoConferida> Marcacoes, IReadOnlyList<PedidoDoRascunho> Pedidos,
    IReadOnlyList<PedidoDoRascunho> NaoEntregues, ParecerPreliminarDoRascunho? ParecerPreliminar)
{
    public static Result<ConclusaoConferida> Conferir(
        ConclusaoInformada informada, IReadOnlyList<string> chavesDeConferencia, ContextoDosPedidos contexto)
    {
        ArgumentNullException.ThrowIfNull(informada);
        ArgumentNullException.ThrowIfNull(chavesDeConferencia);
        ArgumentNullException.ThrowIfNull(contexto);
        IReadOnlyList<FieldError> recusas = Recusas(informada, chavesDeConferencia, contexto);
        return recusas.Count > 0
            ? Result<ConclusaoConferida>.ValidationFailure(recusas)
            : Result<ConclusaoConferida>.Success(Aceita(informada, contexto.Itens));
    }

    /// <summary>
    /// A conclusão com os formulários abertos noutro instante: o pedido do formulário que encerrou passa a não chegar à pessoa.
    /// O que já não chegava e cujo formulário reabriu não se entrega sem conferir de novo.
    /// </summary>
    public Result<ConclusaoConferida> ComOsPrazosDe(IReadOnlySet<string> abertos)
    {
        ArgumentNullException.ThrowIfNull(abertos);
        if (NaoEntregues.Any(pedido => abertos.Contains(pedido.FormularioCodigo)))
        {
            return Result<ConclusaoConferida>.Failure(AvaliacaoDaConvocacaoErrors.PrecondicaoFalhou());
        }

        ILookup<bool, PedidoDoRascunho> porPrazo = Pedidos.ToLookup(pedido => abertos.Contains(pedido.FormularioCodigo));
        return Result<ConclusaoConferida>.Success(
            this with { Pedidos = [.. porPrazo[true]], NaoEntregues = [.. NaoEntregues, .. porPrazo[false]] });
    }

    public override string ToString() => nameof(ConclusaoConferida);

    private static IReadOnlyList<FieldError> Recusas(
        ConclusaoInformada informada, IReadOnlyList<string> chavesDeConferencia, ContextoDosPedidos contexto) =>
    [
        .. ConferenciaDasMarcacoes.Conferir(informada.Marcacoes, chavesDeConferencia),
        // Quem não pode abrir um documento não conferiu o cadastro inteiro.
        .. contexto.Ocultos.Count > 0 ? [new FieldError("marcacoes", ParecerDaBancaErrors.ItemSemAcesso())] : Array.Empty<FieldError>(),
        .. informada.Pedidos is { } pedidos
            ? ConferenciaDosPedidos.Conferir(pedidos, contexto.Itens, contexto.Motivos)
            : [new FieldError("pedidos", PedidoDeReenvioErrors.ListaNaoInformada())],
        .. ConferenciaDosPedidos.ConferirParecer(informada.ParecerPreliminar, contexto.Motivos),
    ];

    private static ConclusaoConferida Aceita(ConclusaoInformada informada, IReadOnlyList<ItemQueAceitaPedido> itens)
    {
        ILookup<bool, PedidoDoRascunho> porPrazo = informada.Pedidos!
            .Select(pedido => (pedido, item: itens.First(item => item.Item == pedido.Item)))
            .ToLookup(static par => par.item.PrazoEncerrado, static par => par.pedido.Guardado(par.item.FormularioCodigo));
        return new([.. informada.Marcacoes.Select(static marcacao => new MarcacaoConferida(marcacao.Chave!, marcacao.RespostaReconhecida!.Value))],
            [.. porPrazo[false]], [.. porPrazo[true]], informada.ParecerPreliminar?.Guardado());
    }
}
