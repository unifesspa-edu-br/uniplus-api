namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Compara o que o item tinha quando o reenvio foi pedido com o que a pessoa enviou depois.</summary>
public static class SituacaoDoItemPedido
{
    /// <param name="item">O documento ou dado pedido.</param>
    /// <param name="conferido">O comprovante em que o item foi conferido; nulo quando nenhum envio o trazia.</param>
    /// <param name="posterior">O envio mais recente do formulário depois da conclusão; nulo quando não houve.</param>
    /// <param name="prazoEncerrado">O prazo do formulário já terminou.</param>
    public static SituacaoDoPedidoDeReenvio De(
        ItemDoPedido item, ComprovanteInscricao? conferido, ComprovanteInscricao? posterior, bool prazoEncerrado)
    {
        ArgumentNullException.ThrowIfNull(item);
        // Reenviar o mesmo conteúdo não atende ao pedido.
        if (posterior is not null && Conteudo(posterior, item) != (conferido is null ? null : Conteudo(conferido, item)))
        {
            return SituacaoDoPedidoDeReenvio.AlteradoNoFormulario;
        }

        return prazoEncerrado ? SituacaoDoPedidoDeReenvio.PrazoEncerrado : SituacaoDoPedidoDeReenvio.Aberto;
    }

    /// <summary>O que o comprovante guarda do item, numa forma que se compara; nulo quando ele não o traz.</summary>
    public static string? Conteudo(ComprovanteInscricao comprovante, ItemDoPedido item)
    {
        ArgumentNullException.ThrowIfNull(comprovante);
        ArgumentNullException.ThrowIfNull(item);
        return item.ExigenciaId is { } exigencia
            ? Arquivos(comprovante, exigencia, item.OcorrenciaId)
            : Resposta(comprovante, item.DadoCodigo!, item.OcorrenciaId);
    }

    private static string? Arquivos(ComprovanteInscricao comprovante, Guid exigenciaId, string? ocorrenciaId)
    {
        string[] resumos =
        [
            .. comprovante.Documentos.Where(documento => documento.ExigenciaId == exigenciaId && documento.OcorrenciaId == ocorrenciaId)
                .SelectMany(static documento => documento.Arquivos).Select(static arquivo => arquivo.HashSha256)
                .Order(StringComparer.Ordinal),
        ];
        return resumos.Length == 0 ? null : string.Join('|', resumos);
    }

    private static string? Resposta(ComprovanteInscricao comprovante, string dadoCodigo, string? ocorrenciaId)
    {
        IReadOnlyDictionary<string, JsonElement>? respostas = ocorrenciaId is null
            ? comprovante.TodasAsRespostas()
            : comprovante.Grupos.Values.SelectMany(static ocorrencias => ocorrencias)
                .FirstOrDefault(ocorrencia => ocorrencia.Id == ocorrenciaId)?.Respostas;
        return respostas is not null && respostas.TryGetValue(dadoCodigo, out JsonElement valor) ? valor.GetRawText() : null;
    }
}
