namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Compara o que há hoje em cada item pedido com o resumo do que a banca conferiu.</summary>
public sealed class SituacoesDosItensPedidos(IPreenchimentoDaConvocacaoRepository preenchimentos, ICifradorDoParecer cifrador)
{
    /// <param name="envios">O envio que a pré-análise tinha e o mais recente depois da conclusão, quando há.</param>
    /// <param name="respostas">As do formulário do pedido; nulas quando não há resposta a comparar.</param>
    internal async Task<IReadOnlyList<ItemEntregue>> DizerAsync(PedidoDeReenvio pedido,
        (ComprovanteInscricao? Conferido, ComprovanteInscricao? Posterior) envios, PreenchimentoDoCandidato? respostas,
        bool prazoEncerrado, CancellationToken cancellationToken)
    {
        List<ItemEntregue> itens = [];
        foreach (ItemDoPedidoDeReenvio gravado in pedido.Itens.OrderBy(static item => item.Id))
        {
            byte[]? depois = envios.Posterior is { } posterior
                ? await cifrador.ResumirAsync(gravado.Id, Conteudo(gravado, posterior, respostas), cancellationToken).ConfigureAwait(false)
                : null;
            itens.Add(new(gravado, envios.Conferido, SituacaoDoItemPedido.De(gravado.ResumoDoConferido, depois, prazoEncerrado)));
        }

        return itens;
    }

    /// <summary>As respostas de cada formulário, lidas uma vez: as mesmas servem a todos os pedidos dele.</summary>
    // Sem envio depois da conclusão, nada mudou, e o formulário nem vem aqui. Com envio, o preenchimento tem as respostas do último, porque o
    // rascunho é recusado depois do primeiro envio do formulário.
    internal async Task<IReadOnlyDictionary<string, PreenchimentoDoCandidato>> RespostasAsync(
        (Guid InscricaoId, Guid ConvocacaoId) alvo, IEnumerable<string> formularios, CancellationToken cancellationToken)
    {
        Dictionary<string, PreenchimentoDoCandidato> respostas = new(StringComparer.Ordinal);
        foreach (string formulario in formularios.Distinct(StringComparer.Ordinal))
        {
            respostas[formulario] = await preenchimentos.ObterConteudoAsync(
                alvo.InscricaoId, [formulario], alvo.ConvocacaoId, cancellationToken).ConfigureAwait(false);
        }

        return respostas;
    }

    private static string? Conteudo(
        ItemDoPedidoDeReenvio gravado, ComprovanteInscricao posterior, PreenchimentoDoCandidato? respostas) =>
        gravado.ExigenciaId is { } exigencia
            ? ArquivosAnalisados.De([.. posterior.Documentos
                .Where(documento => documento.ExigenciaId == exigencia && documento.OcorrenciaId == gravado.OcorrenciaId)
                .SelectMany(static documento => documento.Arquivos).Select(static arquivo => arquivo.HashSha256)]).Sha256DoConjunto
            : ConteudoDoItemPedido.DaResposta(respostas!, new(null, gravado.DadoCodigo, gravado.OcorrenciaId));
}
