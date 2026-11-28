namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using static LeituraDoJsonDoDocumento;

/// <summary>
/// Copia os motivos de decisão do documento que passou pela forma, cada um com a posição que tinha na lista enviada, o lugar pela chave
/// da fase ou da etapa e o tipo de decisão e o código como foram escritos. Os campos só de leitura (descrição, subclassificação, sentido,
/// rótulos e versão de entrada) não são lidos, porque valem o código e o catálogo vivo. O bloco ausente é a lista vazia, e quem confere o que veio é o domínio.
/// </summary>
internal static class MotivosDoDocumentoLidos
{
    internal static MotivoNoDocumento[] De(JsonNode? lista) =>
        [.. Itens(lista).Select(static item => Motivo(item.Posicao, item.Item))];

    private static MotivoNoDocumento Motivo(int posicao, JsonObject motivo) => new(
        posicao,
        Texto(motivo, "faseChave"),
        Texto(motivo, "etapaChave"),
        Texto(motivo, "tipoDeDecisaoCodigo"),
        Texto(motivo, "codigo"),
        Texto(motivo, "justificativaDaInclusao"));
}
