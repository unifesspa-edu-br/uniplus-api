namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <param name="Conferido">O envio do formulário que a pré-análise tinha; nulo se a pessoa ainda não o enviara.</param>
internal sealed record ItemEntregue(ItemDoPedidoDeReenvio Gravado, ComprovanteInscricao? Conferido, SituacaoDoPedidoDeReenvio Situacao)
{
    internal ItemDoPedido Item => new(Gravado.ExigenciaId, Gravado.DadoCodigo, Gravado.OcorrenciaId);
}

/// <param name="Formulario">Nulo quando a convocação já não pede o formulário.</param>
internal sealed record PedidoEntregue(
    ConclusaoDaConvocacao Conclusao, PedidoDeReenvio Pedido, FormularioDaChamada? Formulario, IReadOnlyList<ItemEntregue> Itens);

/// <param name="Posterior">O envio mais recente do formulário depois da conclusão; nulo quando não há.</param>
internal sealed record PedidoGravado(ConclusaoDaConvocacao Conclusao, PedidoDeReenvio Pedido, ComprovanteInscricao? Posterior)
{
    internal bool ComparaRespostas => Posterior is not null && Pedido.Itens.Any(static item => item.DadoCodigo is not null);
}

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

    /// <summary>Os itens que esta pré-análise já pediu e a pessoa ainda não corrigiu: não se pedem de novo.</summary>
    internal HashSet<ItemDoPedido> AguardandoCorrecao(Guid avaliacaoId) =>
    [
        .. Pedidos.Where(pedido => pedido.Conclusao.Conclusao.AvaliacaoId == avaliacaoId)
            .SelectMany(static pedido => pedido.Itens)
            .Where(static item => item.Situacao == SituacaoDoPedidoDeReenvio.Aberto)
            .Select(static item => item.Item),
    ];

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
public sealed class PedidosEntreguesDaConvocacao(IAvaliacoesDaConvocacaoRepository avaliacoes,
    IComprovanteDaInscricaoRepository comprovantes, SituacoesDosItensPedidos situacoes)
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
            .ListarDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<PedidoEntregue> pedidos = await PedidosAsync(
            (inscricaoId, convocacao, instante), conclusoes, emitidos, cancellationToken).ConfigureAwait(false);
        return new(ComOsSubstituidos(pedidos), ComParecer(conclusoes), emitidos, conclusoes);
    }

    private async Task<IReadOnlyList<PedidoEntregue>> PedidosAsync(
        (Guid InscricaoId, ConvocacaoDaPessoa Convocacao, DateTimeOffset Instante) leitura,
        IReadOnlyList<ConclusaoDaConvocacao> conclusoes, IReadOnlyList<ComprovanteInscricao> emitidos,
        CancellationToken cancellationToken)
    {
        PedidoGravado[] gravados = Gravados(leitura.Convocacao, conclusoes, emitidos);
        IReadOnlyDictionary<string, PreenchimentoDoCandidato> respostas = await situacoes.RespostasAsync(
            (leitura.InscricaoId, leitura.Convocacao.Convocacao.Id),
            gravados.Where(static gravado => gravado.ComparaRespostas).Select(static gravado => gravado.Pedido.FormularioCodigo),
            cancellationToken).ConfigureAwait(false);
        List<PedidoEntregue> pedidos = [];
        foreach (PedidoGravado gravado in gravados)
        {
            pedidos.Add(await EntregueAsync((leitura.Convocacao, leitura.Instante), gravado, emitidos, respostas, cancellationToken)
                .ConfigureAwait(false));
        }

        return pedidos;
    }

    private static PedidoGravado[] Gravados(ConvocacaoDaPessoa convocacao, IReadOnlyList<ConclusaoDaConvocacao> conclusoes,
        IReadOnlyList<ComprovanteInscricao> emitidos) =>
    [
        .. conclusoes.SelectMany(conclusao => conclusao.Conclusao.Pedidos
            .OrderBy(static pedido => pedido.FormularioCodigo, StringComparer.Ordinal)
            .Select(pedido => new PedidoGravado(conclusao, pedido, EnviadoDepois(convocacao, conclusao.Conclusao, pedido, emitidos)))),
    ];

    // O item pedido outra vez pela mesma pré-análise vale pelo pedido novo, mesmo que a pessoa volte ao que tinha antes.
    private static IReadOnlyList<PedidoEntregue> ComOsSubstituidos(IReadOnlyList<PedidoEntregue> pedidos)
    {
        Dictionary<(Guid, ItemDoPedido), int> vigente = pedidos
            .SelectMany(static pedido => pedido.Itens.Select(item => (Chave: (pedido.Conclusao.Conclusao.AvaliacaoId, item.Item),
                pedido.Conclusao.Conclusao.Numero)))
            .GroupBy(static pedido => pedido.Chave)
            .ToDictionary(static grupo => grupo.Key, static grupo => grupo.Max(static pedido => pedido.Numero));
        return [.. pedidos.Select(pedido => pedido with
        {
            Itens = [.. pedido.Itens.Select(item =>
                vigente[(pedido.Conclusao.Conclusao.AvaliacaoId, item.Item)] == pedido.Conclusao.Conclusao.Numero
                    ? item
                    : item with { Situacao = SituacaoDoPedidoDeReenvio.SubstituidoPorNovoPedido })],
        })];
    }

    // Só o parecer da última conclusão de cada pré-análise: a conclusão posterior substitui a anterior.
    private static List<ConclusaoDaConvocacao> ComParecer(IReadOnlyList<ConclusaoDaConvocacao> conclusoes) =>
    [
        .. conclusoes.GroupBy(static conclusao => conclusao.Conclusao.AvaliacaoId)
            .Select(static daAvaliacao => daAvaliacao.MaxBy(static conclusao => conclusao.Conclusao.Numero)!)
            .Where(static conclusao => conclusao.Conclusao.ParecerPreliminar is not null),
    ];

    private async Task<PedidoEntregue> EntregueAsync((ConvocacaoDaPessoa Convocacao, DateTimeOffset Instante) leitura, PedidoGravado gravado,
        IReadOnlyList<ComprovanteInscricao> emitidos, IReadOnlyDictionary<string, PreenchimentoDoCandidato> respostas,
        CancellationToken cancellationToken)
    {
        PedidoDeReenvio pedido = gravado.Pedido;
        FormularioDaChamada? formulario = leitura.Convocacao.Formularios
            .FirstOrDefault(daChamada => daChamada.Formulario.Codigo.Valor == pedido.FormularioCodigo);
        bool encerrado = formulario is null || formulario.Prazo.PosicaoDe(leitura.Instante) == PosicaoNaJanela.Depois;
        ComprovanteInscricao? conferido = emitidos.FirstOrDefault(comprovante => comprovante.Id == pedido.ComprovanteId);
        IReadOnlyList<ItemEntregue> itens = await situacoes.DizerAsync(pedido, (conferido, gravado.Posterior),
            respostas.GetValueOrDefault(pedido.FormularioCodigo), encerrado, cancellationToken).ConfigureAwait(false);
        return new(gravado.Conclusao, pedido, formulario, itens);
    }

    private static ComprovanteInscricao? EnviadoDepois(ConvocacaoDaPessoa convocacao, ConclusaoDaPreAnalise conclusao,
        PedidoDeReenvio pedido, IReadOnlyList<ComprovanteInscricao> emitidos) =>
        emitidos.Where(comprovante => comprovante.ConvocacaoId == convocacao.Convocacao.Id
                && comprovante.FormularioCodigo == pedido.FormularioCodigo && comprovante.Instante > conclusao.ConcluidaEm)
            .OrderByDescending(static comprovante => comprovante.Instante).ThenByDescending(static comprovante => comprovante.Id)
            .FirstOrDefault();
}
