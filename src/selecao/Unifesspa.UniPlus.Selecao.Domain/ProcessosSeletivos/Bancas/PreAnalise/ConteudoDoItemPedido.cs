namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que há num item cujo reenvio se pode pedir, numa forma que se compara.</summary>
/// <remarks>
/// A conclusão guarda o resumo do que a banca conferiu: o comprovante não serve de referência, porque não traz o CPF, o número
/// da CIN nem as respostas de cifra individual de quem faz parte da família.
/// </remarks>
public static class ConteudoDoItemPedido
{
    /// <summary>A resposta a um dado, da pessoa candidata ou de quem faz parte da família; nula quando não há.</summary>
    public static string? DaResposta(PreenchimentoDoCandidato preenchimento, ItemDoPedido item)
    {
        ArgumentNullException.ThrowIfNull(preenchimento);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(item.DadoCodigo, nameof(item));
        if (item.OcorrenciaId is { } ocorrenciaId)
        {
            // O identificador é único só no grupo, e o dado pertence a um único grupo.
            return preenchimento.Grupos.Values.SelectMany(static ocorrencias => ocorrencias)
                .Where(ocorrencia => ocorrencia.Id == ocorrenciaId)
                .Select(pessoa => Valor(pessoa.Respostas, item.DadoCodigo)).FirstOrDefault(static valor => valor is not null);
        }

        return Valor(preenchimento.Respostas, item.DadoCodigo) ?? Valor(preenchimento.RespostasSensiveis, item.DadoCodigo);
    }

    private static string? Valor(IReadOnlyDictionary<string, JsonElement> respostas, string dadoCodigo) =>
        respostas.TryGetValue(dadoCodigo, out JsonElement valor) ? DefinicaoDaResposta.EscolhasEmOrdem(valor).GetRawText() : null;
}
