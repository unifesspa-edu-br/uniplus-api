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
    /// Recusa o item básico enviado que difere do de <paramref name="referencia"/>: o conjunto
    /// básico não é alterado pela escrita, só repetido ou omitido. A ordem e o rótulo são do
    /// conjunto, não do cliente: o item gravado antes de uma mudança neles continua repetível.
    /// </summary>
    internal static List<FieldError> Conferir(IReadOnlyList<FatoColetadoInput> enviados, IReadOnlyList<FatoColetadoInput> referencia)
    {
        Dictionary<string, string> canonicos = referencia.ToDictionary(static r => r.FatoCodigo, static r => FormaCanonica(SemPartesEditaveis(r)), StringComparer.Ordinal);
        return [.. enviados.Index()
            .Where(p => p.Item is { } item && ConjuntoBasicoDaInscricao.Fatos.Contains(item.FatoCodigo) && !RepeteOCanonico(item, canonicos))
            .Select(static p => DadoBasicoAlterado(p.Index, p.Item!.FatoCodigo))];
    }

    private static bool RepeteOCanonico(FatoColetadoInput item, Dictionary<string, string> canonicos) =>
        canonicos.TryGetValue(item.FatoCodigo, out string? canonico)
        && !TemValorAusente(item)
        && string.Equals(canonico, FormaCanonica(SemPartesEditaveis(item)), StringComparison.Ordinal);

    private static FieldError DadoBasicoAlterado(int indice, string fatoCodigo) =>
        new($"itens[{indice}]", new DomainError(
            EstruturaFormularioErrorCodes.DadoBasicoAlterado,
            $"O item '{fatoCodigo}' é do conjunto básico de dados do candidato: pode ser repetido como está, ou omitido, mas não alterado."));

    private static FatoColetadoInput SemOrdemNemRotulo(FatoColetadoInput item) =>
        item with { Ordem = 0, Apresentacao = item.Apresentacao is null ? null : item.Apresentacao with { Rotulo = string.Empty } };

    private static FatoColetadoInput SemPartesEditaveis(FatoColetadoInput item)
    {
        FatoColetadoInput semOrdem = SemOrdemNemRotulo(item);
        return item.FatoCodigo == ConjuntoBasicoDaInscricao.ItemComOpcoesConfiguraveis && semOrdem.Regras is not null
            ? semOrdem with { Regras = semOrdem.Regras with { Restricoes = SemOpcoes(semOrdem.Regras.Restricoes) } }
            : semOrdem;
    }

    private static IReadOnlyList<RestricaoValorInput>? SemOpcoes(IReadOnlyList<RestricaoValorInput>? restricoes) =>
        restricoes is null ? null : [.. restricoes.Where(static r => r is null || r.Tipo != TipoRestricaoValor.OpcoesPermitidas.Codigo())];

    /// <summary>
    /// A forma canônica do item na entrada, para conferir que o item básico enviado é o de
    /// referência: os textos aparados, as listas vazias como nulas e o token da obrigatoriedade.
    /// </summary>
    private static string FormaCanonica(FatoColetadoInput item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return JsonSerializer.Serialize(item with
        {
            Apresentacao = ApresentacaoCanonica(item.Apresentacao),
            Regras = RegrasCanonicas(item.Regras),
        });
    }

    private static ApresentacaoDoCampoInput? ApresentacaoCanonica(ApresentacaoDoCampoInput? apresentacao) =>
        apresentacao is null
            ? null
            : apresentacao with
            {
                Rotulo = apresentacao.Rotulo?.Trim() ?? string.Empty,
                Ajuda = string.IsNullOrWhiteSpace(apresentacao.Ajuda) ? null : apresentacao.Ajuda.Trim(),
            };

    private static RegrasDoCampoInput RegrasCanonicas(RegrasDoCampoInput? regras) => new(
        ObrigatoriedadeCanonica(regras?.Obrigatoriedade),
        regras?.Exibicao is { Count: > 0 } exibicao ? PredicadoCanonico(exibicao) : null,
        regras?.Restricoes is { Count: > 0 } restricoes ? [.. restricoes.Select(static r => RestricaoCanonica(r)!)] : null,
        regras?.Impedimento is { } impedimento ? impedimento with { Quando = PredicadoCanonico(impedimento.Quando) } : null);

    private static ObrigatoriedadeInput ObrigatoriedadeCanonica(ObrigatoriedadeInput? obrigatoriedade) => new(
        obrigatoriedade?.Tipo is { } tipo && !string.IsNullOrWhiteSpace(tipo) ? tipo.Trim() : TipoObrigatoriedade.Sempre.Codigo(),
        obrigatoriedade?.Predicado is { Count: > 0 } predicado ? PredicadoCanonico(predicado) : null);

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? PredicadoCanonico(
        IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? predicado) =>
        predicado is null ? null :
            [.. predicado.Select(static clausula => clausula is null ? null! :
                (IReadOnlyList<CondicaoPrecondicaoInput>)[.. clausula.OrderBy(static c => JsonSerializer.Serialize(c), StringComparer.Ordinal)])];

    /// <summary>
    /// A restrição na forma que a escrita grava: lida pelo domínio e devolvida à entrada, para que o
    /// deslocamento omitido de um limite de data e o explícito em zero sejam a mesma restrição. A
    /// restrição ausente ou que o domínio recusa fica como veio, e a recusa sai na própria escrita.
    /// </summary>
    private static RestricaoValorInput? RestricaoCanonica(RestricaoValorInput? restricao) =>
        restricao is not null && EntradaDeRegras.Restricao(restricao) is { IsSuccess: true } lida
            ? OrdenarPredicados(EntradaDeRegras.ParaEntrada(lida.Value!))
            : OrdenarPredicados(restricao);

    private static RestricaoValorInput? OrdenarPredicados(RestricaoValorInput? restricao) =>
        restricao?.Entradas is not { } entradas ? restricao : restricao with
        {
            Entradas = [.. entradas.Select(static e => e is null ? null! : e with { Quando = PredicadoCanonico(e.Quando) })],
        };

    /// <summary>A condição sem valor não tem forma canônica, e o item que a traz não é o de referência.</summary>
    private static bool TemValorAusente(FatoColetadoInput item) =>
        (item.Regras?.Predicados() ?? [])
            .SelectMany(static predicado => predicado ?? [])
            .SelectMany(static clausula => clausula ?? [])
            .Any(static condicao => condicao is not null && condicao.Valor.ValueKind == JsonValueKind.Undefined);
}
