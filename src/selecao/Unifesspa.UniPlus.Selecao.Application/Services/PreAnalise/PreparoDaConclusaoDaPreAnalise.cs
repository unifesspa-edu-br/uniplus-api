namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.MarcacoesDaConferencia;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record ConclusaoPreparada(ConclusaoConferida Conferida, ConclusaoCifrada Cifrada, IReadOnlyCollection<Guid> Comprovantes)
{
    public override string ToString() => nameof(ConclusaoPreparada);
}

/// <summary>Confere o que quem avalia informou e cifra o que a conclusão grava.</summary>
public sealed class PreparoDaConclusaoDaPreAnalise(ContextoDosPedidosDoCadastro contextoDosPedidos, ICifradorDoParecer cifrador)
{
    internal async Task<Result<ConclusaoPreparada>> PrepararAsync(ConclusaoInformada informada, CadastroLidoAntesDasTravas lido,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ConteudoDoCadastro conteudo = lido.Documentos!.Conteudo;
        ContextoDosPedidos? contexto = await contextoDosPedidos
            .MontarAsync(conteudo, lido.Encaminhamento, instante, cancellationToken).ConfigureAwait(false);
        // Só a banca de pré-análise tem pedidos a conferir.
        if (contexto is null)
        {
            return Result<ConclusaoPreparada>.Failure(ConferenciaDaBancaErrors.SomenteNaPreAnalise());
        }

        Result<ConclusaoConferida> conferida = ConclusaoConferida.Conferir(informada, conteudo.ChavesDeConferencia(), contexto);
        return conferida.IsFailure
            ? Result<ConclusaoPreparada>.ValidationFailure(conferida.Errors)
            : Result<ConclusaoPreparada>.Success(await CifrarAsync(conferida.Value!, conteudo, cancellationToken).ConfigureAwait(false));
    }

    private async Task<ConclusaoPreparada> CifrarAsync(
        ConclusaoConferida conferida, ConteudoDoCadastro conteudo, CancellationToken cancellationToken)
    {
        Guid id = Guid.CreateVersion7();
        DocumentosEDadosDoCadastro lidos = conteudo.Documentos.Lido;
        ConteudoCifradoDasMarcacoes marcacoes = await cifrador
            .CifrarAsync(new ConteudoDasMarcacoes(id, conteudo.EscolhaDaListaId, conferida.Marcacoes), cancellationToken).ConfigureAwait(false);
        ConteudoCifradoDoParecer? parecer = conferida.ParecerPreliminar is { } preliminar
            ? await cifrador.CifrarAsync(new ConteudoDoParecerPreliminar(id, preliminar.MotivoId, preliminar.Texto), cancellationToken)
                .ConfigureAwait(false)
            : null;
        PedidoCifrado[] pedidos = await CifrarAsync(conferida.Pedidos, lidos.ComprovantesDosFormularios, cancellationToken)
            .ConfigureAwait(false);
        return new(conferida, new(id, marcacoes, parecer, pedidos),
            [.. lidos.ComprovantesDaRevisao.Union(lidos.ComprovantesDosFormularios.Values)]);
    }

    private async Task<PedidoCifrado[]> CifrarAsync(IReadOnlyList<PedidoDoRascunho> pedidos,
        IReadOnlyDictionary<string, Guid> comprovantes, CancellationToken cancellationToken)
    {
        List<PedidoCifrado> cifrados = [];
        foreach (IGrouping<string, PedidoDoRascunho> doFormulario in pedidos.GroupBy(static pedido => pedido.FormularioCodigo, StringComparer.Ordinal))
        {
            List<ItemCifradoDoPedido> itens = [];
            foreach (PedidoDoRascunho pedido in doFormulario)
            {
                itens.Add(await CifrarAsync(pedido, cancellationToken).ConfigureAwait(false));
            }

            Guid? comprovante = comprovantes.TryGetValue(doFormulario.Key, out Guid enviado) ? enviado : null;
            cifrados.Add(new(doFormulario.Key, comprovante, itens));
        }

        return [.. cifrados];
    }

    private async Task<ItemCifradoDoPedido> CifrarAsync(PedidoDoRascunho pedido, CancellationToken cancellationToken)
    {
        Guid id = Guid.CreateVersion7();
        return new(id, pedido.Item, await cifrador
            .CifrarAsync(new ConteudoDoItemDoPedido(id, pedido.MotivoId, pedido.Explicacao), cancellationToken).ConfigureAwait(false));
    }
}
