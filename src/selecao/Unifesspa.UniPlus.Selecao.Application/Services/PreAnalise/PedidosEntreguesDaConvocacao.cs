namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <param name="Conferido">O envio em que o item foi conferido; nulo quando nenhum o trazia.</param>
internal sealed record ItemEntregue(ItemDoPedidoDeReenvio Gravado, ComprovanteInscricao? Conferido, SituacaoDoPedidoDeReenvio Situacao)
{
    internal ItemDoPedido Item => new(Gravado.ExigenciaId, Gravado.DadoCodigo, Gravado.OcorrenciaId);
}

/// <param name="Formulario">Nulo quando a convocação já não pede o formulário.</param>
internal sealed record PedidoEntregue(
    ConclusaoDaConvocacao Conclusao, PedidoDeReenvio Pedido, FormularioDaChamada? Formulario, IReadOnlyList<ItemEntregue> Itens);

internal readonly record struct ContagemDePedidos(int Pedidos, int Abertos);

/// <param name="ComParecer">A última conclusão de cada pré-análise, quando ela registrou parecer preliminar.</param>
internal sealed record EntregaDaPreAnalise(
    IReadOnlyList<PedidoEntregue> Pedidos, IReadOnlyList<ConclusaoDaConvocacao> ComParecer,
    IReadOnlyList<ComprovanteInscricao> Comprovantes, IReadOnlyList<ConclusaoDaConvocacao> Conclusoes)
{
    internal static readonly EntregaDaPreAnalise Nenhuma = new([], [], [], []);

    internal bool TemParecerPreliminar => ComParecer.Count > 0;

    /// <summary>Só o que estas bancas de pré-análise entregaram.</summary>
    internal EntregaDaPreAnalise DasBancas(HashSet<Guid> bancas) => this with
    {
        Pedidos = [.. Pedidos.Where(pedido => bancas.Contains(pedido.Conclusao.BancaId))],
        ComParecer = [.. ComParecer.Where(conclusao => bancas.Contains(conclusao.BancaId))],
        Conclusoes = [.. Conclusoes.Where(conclusao => bancas.Contains(conclusao.BancaId))],
    };

    /// <summary>Quantos itens de cada formulário tiveram reenvio pedido, e quantos ainda o aguardam.</summary>
    internal Dictionary<string, ContagemDePedidos> PorFormulario() => Pedidos
        .GroupBy(static pedido => pedido.Pedido.FormularioCodigo, StringComparer.Ordinal)
        .ToDictionary(static grupo => grupo.Key, static grupo => Contar(grupo.SelectMany(static pedido => pedido.Itens)), StringComparer.Ordinal);

    private static ContagemDePedidos Contar(IEnumerable<ItemEntregue> itens)
    {
        ILookup<ItemDoPedido, SituacaoDoPedidoDeReenvio> porItem = itens.ToLookup(static item => item.Item, static item => item.Situacao);
        return new(porItem.Count, porItem.Count(static item => item.Contains(SituacaoDoPedidoDeReenvio.Aberto)));
    }
}

/// <summary>O que as pré-análises concluídas entregaram à pessoa numa convocação, com a situação de cada item pedido.</summary>
public sealed class PedidosEntreguesDaConvocacao(
    IAvaliacoesDaConvocacaoRepository avaliacoes, IComprovanteDaInscricaoRepository comprovantes)
{
    internal async Task<EntregaDaPreAnalise> LerAsync(
        Guid inscricaoId, ConvocacaoDaPessoa convocacao, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        IReadOnlyList<ConclusaoDaConvocacao> conclusoes = await avaliacoes
            .ListarConclusoesDaConvocacaoAsync(inscricaoId, convocacao.Convocacao.Id, cancellationToken).ConfigureAwait(false);
        if (conclusoes.Count == 0)
        {
            return EntregaDaPreAnalise.Nenhuma;
        }

        IReadOnlyList<ComprovanteInscricao> emitidos = await comprovantes
            .ListarComRespostasAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        return new([.. conclusoes.SelectMany(conclusao => conclusao.Conclusao.Pedidos
                .OrderBy(static pedido => pedido.FormularioCodigo, StringComparer.Ordinal)
                .Select(pedido => Entregue(conclusao, pedido, convocacao, emitidos, instante)))],
            ComParecer(conclusoes), emitidos, conclusoes);
    }

    // Só o parecer da última conclusão de cada pré-análise: a conclusão posterior substitui a anterior.
    private static List<ConclusaoDaConvocacao> ComParecer(IReadOnlyList<ConclusaoDaConvocacao> conclusoes) =>
    [
        .. conclusoes.GroupBy(static conclusao => conclusao.Conclusao.AvaliacaoId)
            .Select(static daAvaliacao => daAvaliacao.Last())
            .Where(static conclusao => conclusao.Conclusao.ParecerPreliminar is not null),
    ];

    private static PedidoEntregue Entregue(ConclusaoDaConvocacao conclusao, PedidoDeReenvio pedido, ConvocacaoDaPessoa convocacao,
        IReadOnlyList<ComprovanteInscricao> emitidos, DateTimeOffset instante)
    {
        FormularioDaChamada? formulario = convocacao.Formularios
            .FirstOrDefault(daChamada => daChamada.Formulario.Codigo.Valor == pedido.FormularioCodigo);
        ComprovanteInscricao? posterior = MaisRecente(emitidos.Where(comprovante =>
            comprovante.ConvocacaoId == convocacao.Convocacao.Id && comprovante.FormularioCodigo == pedido.FormularioCodigo
            && comprovante.Instante > conclusao.Conclusao.ConcluidaEm));
        bool encerrado = formulario is null || formulario.Prazo.PosicaoDe(instante) == PosicaoNaJanela.Depois;
        return new(conclusao, pedido, formulario,
            [.. pedido.Itens.OrderBy(static item => item.Id).Select(item => Entregue(conclusao, pedido, item, emitidos, (posterior, encerrado)))]);
    }

    private static ItemEntregue Entregue(ConclusaoDaConvocacao conclusao, PedidoDeReenvio pedido, ItemDoPedidoDeReenvio gravado,
        IReadOnlyList<ComprovanteInscricao> emitidos, (ComprovanteInscricao? Posterior, bool PrazoEncerrado) depois)
    {
        ItemDoPedido item = new(gravado.ExigenciaId, gravado.DadoCodigo, gravado.OcorrenciaId);
        // O formulário nunca enviado nesta convocação foi conferido pelo envio que a pré-análise tinha à vista.
        ComprovanteInscricao? conferido = pedido.ComprovanteId is { } enviado
            ? emitidos.FirstOrDefault(comprovante => comprovante.Id == enviado)
            : MaisRecente(emitidos.Where(comprovante => conclusao.Conclusao.ComprovantesConferidos.Contains(comprovante.Id)
                && SituacaoDoItemPedido.Conteudo(comprovante, item) is not null));
        return new(gravado, conferido, SituacaoDoItemPedido.De(item, conferido, depois.Posterior, depois.PrazoEncerrado));
    }

    private static ComprovanteInscricao? MaisRecente(IEnumerable<ComprovanteInscricao> comprovantes) =>
        comprovantes.OrderByDescending(static comprovante => comprovante.Instante)
            .ThenByDescending(static comprovante => comprovante.Id).FirstOrDefault();
}
