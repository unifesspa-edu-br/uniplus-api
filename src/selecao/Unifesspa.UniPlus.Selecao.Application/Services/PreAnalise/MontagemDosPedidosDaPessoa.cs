namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

/// <summary>O que se entregou à pessoa, pelo item a que se refere, como a banca o lê.</summary>
internal sealed record PedidosEntreguesNaLeituraDaBanca(
    ILookup<ItemDoPedido, PedidoDeReenvioDoItemDto> PorItem, IReadOnlyList<ParecerPreliminarEntregueDto> Pareceres);

/// <summary>Decifra o que se entregou à pessoa e o escreve para ela e para a banca.</summary>
public sealed class MontagemDosPedidosDaPessoa(
    IMotivoDeDecisaoDoProcessoRepository motivos, ICifradorDoParecer cifrador, IComprovanteDaInscricaoRepository comprovantes)
{
    internal async Task<PedidosDeReenvioDaConvocacaoDto> MontarAsync(
        Guid processoId, Inscricao inscricao, ConvocacaoDaPessoa convocacao, EntregaDaPreAnalise entrega, CancellationToken cancellationToken)
    {
        if (entrega.Pedidos.Count == 0 && !entrega.TemParecerPreliminar)
        {
            return new([], []);
        }

        Func<Guid, MotivoEntregueDto> motivo = await MotivosAsync(processoId, convocacao, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ComprovanteInscricao> emitidos = await ComprovantesParaPessoaAsync(inscricao.Id, entrega, cancellationToken).ConfigureAwait(false);
        return new(
            await PedidosAsync(new(inscricao, convocacao, emitidos), entrega.Pedidos, motivo, cancellationToken).ConfigureAwait(false),
            await PareceresAsync(convocacao, entrega.ComParecer, motivo, cancellationToken).ConfigureAwait(false));
    }

    private async Task<IReadOnlyList<ComprovanteInscricao>> ComprovantesParaPessoaAsync(
        Guid inscricaoId, EntregaDaPreAnalise entrega, CancellationToken cancellationToken)
    {
        HashSet<string> ocorrencias = [.. entrega.Pedidos.SelectMany(static pedido => pedido.Itens)
            .Select(static item => item.Item.OcorrenciaId).OfType<string>()];
        List<ComprovanteInscricao> emitidos = [];
        foreach (ComprovanteInscricao comprovante in entrega.Comprovantes)
        {
            bool citado = comprovante.Grupos.Values.SelectMany(static grupo => grupo).Any(pessoa => ocorrencias.Contains(pessoa.Id));
            emitidos.Add(citado ? await comprovantes.ObterPorIdAsync(inscricaoId, comprovante.Id, cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidOperationException($"O comprovante {comprovante.Id} consta dos envios e não está guardado.") : comprovante);
        }

        return emitidos;
    }

    private async Task<List<PedidoDeReenvioDaPessoaDto>> PedidosAsync(NomesDosItensPedidos nomes, IReadOnlyList<PedidoEntregue> entregues,
        Func<Guid, MotivoEntregueDto> motivo, CancellationToken cancellationToken)
    {
        List<PedidoDeReenvioDaPessoaDto> pedidos = [];
        foreach (PedidoEntregue pedido in entregues)
        {
            pedidos.Add(await PedidoAsync(pedido, nomes, motivo, cancellationToken).ConfigureAwait(false));
        }

        return pedidos;
    }

    internal async Task<PedidosEntreguesNaLeituraDaBanca> ParaABancaAsync(
        Guid processoId, ConvocacaoDaPessoa convocacao, EntregaDaPreAnalise entrega, CancellationToken cancellationToken)
    {
        Func<Guid, MotivoEntregueDto> motivo = await MotivosAsync(processoId, convocacao, cancellationToken).ConfigureAwait(false);
        List<(ItemDoPedido Item, PedidoDeReenvioDoItemDto Pedido)> itens = [];
        foreach (PedidoEntregue pedido in entrega.Pedidos.OrderByDescending(static pedido => pedido.Conclusao.Conclusao.ConcluidaEm))
        {
            foreach (ItemEntregue item in pedido.Itens)
            {
                itens.Add((item.Item, await ParaABancaAsync(
                    item, pedido.Conclusao.Conclusao.ConcluidaEm, motivo, cancellationToken).ConfigureAwait(false)));
            }
        }

        return new(itens.ToLookup(static item => item.Item, static item => item.Pedido),
            await PareceresAsync(convocacao, entrega.ComParecer, motivo, cancellationToken).ConfigureAwait(false));
    }

    private async Task<PedidoDeReenvioDoItemDto> ParaABancaAsync(ItemEntregue item, DateTimeOffset pedidoEm,
        Func<Guid, MotivoEntregueDto> motivo, CancellationToken cancellationToken)
    {
        ConteudoDoItemDoPedido conteudo = await DecifrarAsync(item, cancellationToken).ConfigureAwait(false);
        return new(item.Gravado.Id, motivo(conteudo.MotivoId), conteudo.Explicacao, pedidoEm,
            CodigoComRotulo<SituacaoDoPedidoDeReenvio>.De(item.Situacao));
    }

    private Task<ConteudoDoItemDoPedido> DecifrarAsync(ItemEntregue item, CancellationToken cancellationToken) =>
        cifrador.DecifrarItemDoPedidoAsync(item.Gravado.Id, item.Gravado.Conteudo, cancellationToken);

    private async Task<Func<Guid, MotivoEntregueDto>> MotivosAsync(
        Guid processoId, ConvocacaoDaPessoa convocacao, CancellationToken cancellationToken)
    {
        IReadOnlyList<MotivoDeDecisaoDoProcesso> daVersao = await motivos
            .ListarDaVersaoPublicadaAsync(processoId, convocacao.Versao.Congelada.NumeroVersao, cancellationToken).ConfigureAwait(false) ?? [];
        return id => Motivo(daVersao, id);
    }

    // O motivo gravado é o da versão da chamada: se não está nela, o que se gravou não se explica.
    private static MotivoEntregueDto Motivo(IReadOnlyList<MotivoDeDecisaoDoProcesso> daVersao, Guid motivoId)
    {
        MotivoDeDecisaoDoProcesso motivo = daVersao.First(motivo => motivo.MotivoDeDecisaoOrigemId == motivoId);
        return new(motivo.Codigo.Valor, motivo.Descricao);
    }

    private async Task<PedidoDeReenvioDaPessoaDto> PedidoAsync(PedidoEntregue pedido, NomesDosItensPedidos nomes,
        Func<Guid, MotivoEntregueDto> motivo, CancellationToken cancellationToken)
    {
        List<ItemPedidoDaPessoaDto> itens = [];
        foreach (ItemEntregue item in pedido.Itens)
        {
            ConteudoDoItemDoPedido conteudo = await DecifrarAsync(item, cancellationToken).ConfigureAwait(false);
            itens.Add(nomes.Identificar(new(item.Gravado.Id, string.Empty, motivo(conteudo.MotivoId), conteudo.Explicacao,
                CodigoComRotulo<SituacaoDoPedidoDeReenvio>.De(item.Situacao)), item));
        }

        return new(pedido.Pedido.Id, CodigoComRotulo<OrigemDoPedidoDeReenvio>.De(OrigemDoPedidoDeReenvio.PreAnalise),
            pedido.Pedido.FormularioCodigo, pedido.Formulario?.Formulario.Titulo, pedido.Conclusao.Conclusao.ConcluidaEm,
            pedido.Formulario?.Prazo.Fim, itens);
    }

    private async Task<List<ParecerPreliminarEntregueDto>> PareceresAsync(ConvocacaoDaPessoa convocacao,
        IReadOnlyList<ConclusaoDaConvocacao> comParecer, Func<Guid, MotivoEntregueDto> motivo, CancellationToken cancellationToken)
    {
        List<ParecerPreliminarEntregueDto> pareceres = [];
        foreach (ConclusaoDaConvocacao conclusao in comParecer)
        {
            ConteudoDoParecerPreliminar conteudo = await cifrador.DecifrarParecerPreliminarAsync(
                conclusao.Conclusao.Id, conclusao.Conclusao.ParecerPreliminar!, cancellationToken).ConfigureAwait(false);
            string etapa = convocacao.Versao.Lida.Configuracao.Avaliacao.Etapas
                .Single(etapa => etapa.Bancas.Any(banca => banca.Id == conclusao.BancaId)).Nome;
            pareceres.Add(new(etapa, conclusao.Conclusao.ConcluidaEm, motivo(conteudo.MotivoId), conteudo.Texto));
        }

        return pareceres;
    }
}
