namespace Unifesspa.UniPlus.Regras.Formularios;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;

internal static class RepeticaoDoItemBasico
{
    /// <summary>
    /// Recusa o item básico enviado que difere do conjunto e do item gravado.
    /// </summary>
    internal static List<FieldError> Conferir(IReadOnlyList<DadoColetadoInput> enviados, IReadOnlyList<DadoColetadoInput> doConjunto, IReadOnlyList<DadoColetadoInput> gravados)
    {
        Dictionary<string, string> itensDoConjunto = doConjunto.ToDictionary(static r => r.DadoCodigo, static r => FormaComparavel(SemOrdemNemRotulo(r)), StringComparer.Ordinal);
        Dictionary<string, string> itensGravados = gravados.GroupBy(static r => r.DadoCodigo, StringComparer.Ordinal)
            .ToDictionary(static g => g.Key, static g => FormaComparavel(SemOrdemNemRotulo(g.First())), StringComparer.Ordinal);
        return [.. enviados.Index()
            .Where(p => p.Item is { } item && ConjuntoBasicoDaInscricao.Dados.Contains(item.DadoCodigo) && !RepeteOItemDoConjunto(item, itensDoConjunto) && !RepeteOItemDoConjunto(item, itensGravados))
            .Select(static p => DadoBasicoAlterado(p.Index, p.Item!.DadoCodigo))];
    }

    private static bool RepeteOItemDoConjunto(DadoColetadoInput item, Dictionary<string, string> itensDoConjunto) =>
        itensDoConjunto.TryGetValue(item.DadoCodigo, out string? doConjunto)
        && !TemValorAusente(item)
        && string.Equals(doConjunto, FormaComparavel(SemOrdemNemRotulo(item)), StringComparison.Ordinal);

    private static FieldError DadoBasicoAlterado(int indice, string dadoCodigo) =>
        new($"itens[{indice}]", new DomainError(
            EstruturaFormularioErrorCodes.DadoBasicoAlterado,
            $"O item '{dadoCodigo}' é do conjunto básico de dados do candidato: pode ser repetido como está, ou omitido, mas não alterado."));

    private static DadoColetadoInput SemOrdemNemRotulo(DadoColetadoInput item) =>
        item with { Ordem = 0, Apresentacao = item.Apresentacao is null ? null : item.Apresentacao with { Rotulo = string.Empty } };

    /// <summary>A forma do item usada na comparação, com textos e regras ajustados à escrita.</summary>
    private static string FormaComparavel(DadoColetadoInput item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return JsonSerializer.Serialize(item with
        {
            Apresentacao = ApresentacaoComparavel(item.Apresentacao),
            Regras = RegrasComparaveis(item.Regras),
        });
    }

    private static ApresentacaoDoCampoInput? ApresentacaoComparavel(ApresentacaoDoCampoInput? apresentacao) =>
        apresentacao is null
            ? null
            : apresentacao with
            {
                Rotulo = apresentacao.Rotulo?.Trim() ?? string.Empty,
                Ajuda = string.IsNullOrWhiteSpace(apresentacao.Ajuda) ? null : apresentacao.Ajuda.Trim(),
            };

    private static RegrasDoCampoInput RegrasComparaveis(RegrasDoCampoInput? regras) => new(
        ObrigatoriedadeComparavel(regras?.Obrigatoriedade),
        regras?.Exibicao is { Count: > 0 } exibicao ? PredicadoComparavel(exibicao) : null,
        regras?.Restricoes is { Count: > 0 } restricoes ? [.. restricoes.Select(static r => RestricaoComparavel(r)!)] : null,
        regras?.Impedimento is { } impedimento ? impedimento with { Quando = PredicadoComparavel(impedimento.Quando) } : null);

    private static ObrigatoriedadeInput ObrigatoriedadeComparavel(ObrigatoriedadeInput? obrigatoriedade) => new(
        obrigatoriedade?.Tipo is { } tipo && !string.IsNullOrWhiteSpace(tipo) ? tipo.Trim() : TipoObrigatoriedade.Sempre.Codigo(),
        obrigatoriedade?.Predicado is { Count: > 0 } predicado ? PredicadoComparavel(predicado) : null);

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? PredicadoComparavel(
        IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? predicado) =>
        predicado is null ? null :
            [.. predicado.Select(static clausula => clausula is null ? null! :
                (IReadOnlyList<CondicaoPrecondicaoInput>)[.. clausula.OrderBy(static c => JsonSerializer.Serialize(c), StringComparer.Ordinal)])];

    /// <summary>
    /// A restrição na forma que a escrita grava: lida pelo domínio e devolvida à entrada, para que o
    /// deslocamento omitido de um limite de data e o explícito em zero sejam a mesma restrição. A
    /// restrição ausente ou que o domínio recusa fica como veio, e a recusa sai na própria escrita.
    /// </summary>
    private static RestricaoValorInput? RestricaoComparavel(RestricaoValorInput? restricao) =>
        restricao is not null && EntradaDeRegras.Restricao(restricao) is { IsSuccess: true } lida
            ? OrdenarPredicados(EntradaDeRegras.ParaEntrada(lida.Value!))
            : OrdenarPredicados(restricao);

    private static RestricaoValorInput? OrdenarPredicados(RestricaoValorInput? restricao) =>
        restricao?.Entradas is not { } entradas ? restricao : restricao with
        {
            Entradas = [.. entradas.Select(static e => e is null ? null! : e with { Quando = PredicadoComparavel(e.Quando) })],
        };

    /// <summary>A condição sem valor impede a comparação com o item do conjunto do código.</summary>
    private static bool TemValorAusente(DadoColetadoInput item) =>
        (item.Regras?.Predicados() ?? [])
            .SelectMany(static predicado => predicado ?? [])
            .SelectMany(static clausula => clausula ?? [])
            .Any(static condicao => condicao is not null && condicao.Valor.ValueKind == JsonValueKind.Undefined);
}
