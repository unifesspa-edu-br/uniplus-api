namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using static LeituraDoJsonDoDocumento;

/// <summary>
/// Copia a divulgação do resultado e a taxa de inscrição do documento que passou pela forma, com os códigos como foram escritos. A
/// regra do nome abreviado e os rótulos dos fundamentos são só de leitura e não são lidos. O bloco ausente é nulo, e quem confere o
/// que falta é o domínio.
/// </summary>
internal static class DivulgacaoETaxaDoDocumentoLidas
{
    internal static DivulgacaoNoDocumento? Divulgacao(JsonObject documento) => Objeto(documento, "divulgacao") is { } bloco
        ? new([.. Textos(bloco, "camposPublicos")], Texto(bloco, "justificativa"))
        : null;

    internal static TaxaNoDocumento? Taxa(JsonObject documento) => Objeto(documento, "taxaDeInscricao") is { } bloco
        ? new(Valor<bool>(bloco, "cobra"), NumeroComoTexto(bloco, "valor"), [.. Textos(bloco, "fundamentos")])
        : null;
}
