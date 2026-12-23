namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.MarcacoesDaConferencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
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
public sealed class PreparoDaConclusaoDaPreAnalise(ContextoDosPedidosDoCadastro contextoDosPedidos, ICifradorDoParecer cifrador,
    IPreenchimentoDaConvocacaoRepository preenchimentos, FormulariosDaBancaNaConvocacao formularios)
{
    internal async Task<Result<ConclusaoPreparada>> PrepararAsync(ConclusaoInformada informada, CadastroLidoAntesDasTravas lido,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ConteudoDoCadastro conteudo = lido.Documentos!.Conteudo;
        ContextoDosPedidos? contexto = await contextoDosPedidos
            .MontarAsync(conteudo, (lido.Avaliacao.Id, lido.Encaminhamento), instante, cancellationToken).ConfigureAwait(false);
        // Só a banca de pré-análise tem pedidos a conferir.
        if (contexto is null)
        {
            return Result<ConclusaoPreparada>.Failure(ConferenciaDaBancaErrors.SomenteNaPreAnalise());
        }

        Result<ConclusaoConferida> conferida = ConclusaoConferida.Conferir(informada, conteudo.ChavesDeConferencia(), contexto);
        return conferida.IsFailure
            ? Result<ConclusaoPreparada>.ValidationFailure(conferida.Errors)
            : Result<ConclusaoPreparada>.Success(
                await CifrarAsync(conferida.Value!, conteudo, lido.Encaminhamento, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>
    /// A conclusão preparada noutro instante, sem cifrar de novo: o pedido do formulário que encerrou desde então deixa de
    /// chegar à pessoa.
    /// </summary>
    internal async Task<Result<ConclusaoPreparada>> NoInstanteAsync(ConclusaoPreparada preparada, CadastroLidoAntesDasTravas lido,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        HashSet<string> abertos = await AbertosAsync(lido, instante, cancellationToken).ConfigureAwait(false);
        Result<ConclusaoConferida> conferida = preparada.Conferida.ComOsPrazosDe(abertos);
        return conferida.IsFailure
            ? Result<ConclusaoPreparada>.Failure(conferida.Error!)
            : Result<ConclusaoPreparada>.Success(preparada with
            {
                Conferida = conferida.Value!,
                Cifrada = preparada.Cifrada with
                {
                    Pedidos = [.. preparada.Cifrada.Pedidos.Where(pedido => abertos.Contains(pedido.FormularioCodigo))],
                },
            });
    }

    private async Task<HashSet<string>> AbertosAsync(
        CadastroLidoAntesDasTravas lido, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        EncaminhamentoDaConvocacao encaminhamento = lido.Encaminhamento;
        IReadOnlyList<FormularioDaChamada> daBanca = await formularios.ListarAsync(encaminhamento.ProcessoSeletivoId,
            lido.Documentos!.Conteudo.PreAnalise!.Banca, encaminhamento.InscricaoId, encaminhamento.ConvocacaoId,
            cancellationToken).ConfigureAwait(false);
        return ContextoDosPedidosDoCadastro.Abertos(daBanca, instante);
    }

    private async Task<ConclusaoPreparada> CifrarAsync(ConclusaoConferida conferida, ConteudoDoCadastro conteudo,
        EncaminhamentoDaConvocacao encaminhamento, CancellationToken cancellationToken)
    {
        Guid id = Guid.CreateVersion7();
        DocumentosEDadosDoCadastro lidos = conteudo.Documentos.Lido;
        ConteudoCifradoDasMarcacoes marcacoes = await cifrador
            .CifrarAsync(new ConteudoDasMarcacoes(id, conteudo.EscolhaDaListaId, conferida.Marcacoes), cancellationToken).ConfigureAwait(false);
        ConteudoCifradoDoParecer? parecer = await CifrarAsync(id, conferida.ParecerPreliminar, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<DocumentoCifradoDaPreAnalise> documentos = await cifrador
            .CifrarAsync(DocumentosAbriveisDaPreAnalise.De(lidos.Documentos), cancellationToken).ConfigureAwait(false);
        PedidoCifrado[] pedidos = await CifrarAsync(conferida.Pedidos, lidos, encaminhamento, cancellationToken)
            .ConfigureAwait(false);
        return new(conferida, new(id, marcacoes, parecer, pedidos, documentos),
            [.. lidos.ComprovantesDaRevisao.Union(lidos.ComprovantesDosFormularios.Values)]);
    }

    private async Task<ConteudoCifradoDoParecer?> CifrarAsync(
        Guid conclusaoId, ParecerPreliminarDoRascunho? parecer, CancellationToken cancellationToken) =>
        parecer is null
            ? null
            : await cifrador.CifrarAsync(new ConteudoDoParecerPreliminar(conclusaoId, parecer.MotivoId, parecer.Texto), cancellationToken)
                .ConfigureAwait(false);

    private async Task<PedidoCifrado[]> CifrarAsync(IReadOnlyList<PedidoDoRascunho> pedidos, DocumentosEDadosDoCadastro lidos,
        EncaminhamentoDaConvocacao encaminhamento, CancellationToken cancellationToken)
    {
        List<PedidoCifrado> cifrados = [];
        foreach (IGrouping<string, PedidoDoRascunho> doFormulario in pedidos.GroupBy(static pedido => pedido.FormularioCodigo, StringComparer.Ordinal))
        {
            IReadOnlyList<ItemCifradoDoPedido> itens = await ItensAsync(doFormulario, lidos, encaminhamento, cancellationToken)
                .ConfigureAwait(false);

            Guid? comprovante = lidos.ComprovantesDosFormularios.TryGetValue(doFormulario.Key, out Guid enviado) ? enviado : null;
            cifrados.Add(new(doFormulario.Key, comprovante, itens));
        }

        return [.. cifrados];
    }

    private async Task<IReadOnlyList<ItemCifradoDoPedido>> ItensAsync(IGrouping<string, PedidoDoRascunho> doFormulario,
        DocumentosEDadosDoCadastro lidos, EncaminhamentoDaConvocacao encaminhamento, CancellationToken cancellationToken)
    {
        PreenchimentoDoCandidato respostas = await preenchimentos.ObterConteudoAsync(encaminhamento.InscricaoId,
            [doFormulario.Key], encaminhamento.ConvocacaoId, cancellationToken).ConfigureAwait(false);
        List<ItemCifradoDoPedido> itens = [];
        foreach (PedidoDoRascunho pedido in doFormulario)
        {
            itens.Add(await CifrarAsync(pedido, Conferido(pedido.Item, lidos, respostas), cancellationToken).ConfigureAwait(false));
        }

        return itens;
    }

    private async Task<ItemCifradoDoPedido> CifrarAsync(
        PedidoDoRascunho pedido, string? conferido, CancellationToken cancellationToken)
    {
        Guid id = Guid.CreateVersion7();
        return new(id, pedido.Item, await cifrador
                .CifrarAsync(new ConteudoDoItemDoPedido(id, pedido.MotivoId, pedido.Explicacao), cancellationToken).ConfigureAwait(false),
            await cifrador.ResumirAsync(id, conferido, cancellationToken).ConfigureAwait(false));
    }

    // Os arquivos são os que a banca viu. A resposta vem do preenchimento, na mesma forma em que se compara depois: depois do primeiro envio o
    // rascunho é recusado, então o preenchimento guarda as respostas do último envio.
    private static string? Conferido(ItemDoPedido item, DocumentosEDadosDoCadastro lidos, PreenchimentoDoCandidato respostas) =>
        item.ExigenciaId is { } exigencia
            ? ArquivosAnalisados.De([.. lidos.Documentos
                .Where(documento => documento.Exigencia.Id == exigencia && documento.OcorrenciaId == item.OcorrenciaId)
                .SelectMany(static documento => documento.Arquivos).Select(static arquivo => arquivo.HashSha256)]).Sha256DoConjunto
            : ConteudoDoItemPedido.DaResposta(respostas, item);
}
