namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using System.Text.Json;

using Domain.Errors;
using Domain.ValueObjects;

using Kernel.Results;

/// <summary>
/// Interpreta o valor JSON polimórfico de <c>FormatosPermitidos</c>, resolvido por <see cref="JsonValueKind"/>
/// e não por um DTO discriminado. A ausência estrutural (propriedade ausente ou <c>null</c> explícito) é
/// distinta de "veio, mas em forma inválida": a primeira é <c>FormatosPermitidos.Obrigatorio</c>, a
/// segunda <c>FormatosPermitidos.FormaInvalida</c>. Cada item da lista aceita um texto (<c>"PDF"</c>, sem
/// teto por formato) ou um objeto <c>{formato, tamanhoMaximoBytesMax}</c> (com teto por formato).
/// </summary>
internal static class EscritaDosFormatosPermitidos
{
    private const string FormaInvalida = "FormatosPermitidos.FormaInvalida";

    public static Result<FormatosPermitidos> Resolver(JsonElement? valor)
    {
        if (valor is not { } elemento)
        {
            return Result<FormatosPermitidos>.Failure(new DomainError(
                "FormatosPermitidos.Obrigatorio",
                "FormatosPermitidos é obrigatório: declare QUALQUER ou uma lista com ao menos um formato."));
        }

        return elemento.ValueKind switch
        {
            JsonValueKind.String => ResolverTexto(elemento),
            JsonValueKind.Array => ResolverLista(elemento),
            _ => Result<FormatosPermitidos>.Failure(RecusaDaForma()),
        };
    }

    private static Result<FormatosPermitidos> ResolverTexto(JsonElement elemento) =>
        string.Equals(elemento.GetString(), "QUALQUER", StringComparison.Ordinal)
            ? FormatosPermitidos.Criar(qualquer: true, entradas: null)
            : Result<FormatosPermitidos>.Failure(RecusaDaForma());

    private static Result<FormatosPermitidos> ResolverLista(JsonElement lista)
    {
        List<FormatoLido> lidos = [.. lista.EnumerateArray().Select(ResolverItem)];
        List<FieldError> recusas = [.. lidos.SelectMany((item, i) => item.Recusas.Select(erro => new FieldError($"[{i}]", erro)))];
        List<(string? Formato, int? TamanhoMaximoBytesMax)> entradas = [.. lidos.Select(item => (item.Formato, item.TamanhoMaximoBytesMax))];
        if (recusas.Count == 0)
        {
            return FormatosPermitidos.Criar(false, [.. entradas.Select(item => (item.Formato!, item.TamanhoMaximoBytesMax))]);
        }

        recusas.AddRange(FormatosPermitidos.RecusasDosItens(entradas));
        return Result<FormatosPermitidos>.ValidationFailure(recusas);
    }

    private static FormatoLido ResolverItem(JsonElement item) => item.ValueKind switch
    {
        JsonValueKind.String => new(item.GetString() ?? string.Empty, null, []),
        JsonValueKind.Object => ResolverObjeto(item),
        _ => new(null, null, [new DomainError(FormaInvalida, "Cada item da lista de formatos permitidos deve ser um texto ou um objeto {formato, tamanhoMaximoBytesMax}.")]),
    };

    private static FormatoLido ResolverObjeto(JsonElement item)
    {
        string? formato = FormatoDoObjeto(item);
        Result<int?> tamanho = ResolverTamanhoMaximoBytesMax(item);
        List<DomainError> recusas = [];
        if (formato is null)
        {
            recusas.Add(new DomainError(FormaInvalida, "Cada item da lista de formatos permitidos deve declarar 'formato'."));
        }

        recusas.AddRange(tamanho.Errors.Select(static erro => erro.Error));
        return new(formato, tamanho.Value, recusas);
    }

    private sealed record FormatoLido(string? Formato, int? TamanhoMaximoBytesMax, IReadOnlyList<DomainError> Recusas);

    private static string? FormatoDoObjeto(JsonElement item) =>
        item.TryGetProperty("formato", out JsonElement formato) && formato.ValueKind == JsonValueKind.String
            ? formato.GetString()
            : null;

    // <c>tamanhoMaximoBytesMax</c> ausente ou <c>null</c> é "sem teto por formato". Qualquer outra forma
    // que não seja um inteiro é malformada: falha nomeada, nunca convertida em silêncio nem deixada
    // estourar em GetInt32, que viraria 500 em vez de 422.
    private static Result<int?> ResolverTamanhoMaximoBytesMax(JsonElement item)
    {
        if (!item.TryGetProperty("tamanhoMaximoBytesMax", out JsonElement tamanhoElemento)
            || tamanhoElemento.ValueKind == JsonValueKind.Null)
        {
            return Result<int?>.Success(null);
        }

        return tamanhoElemento.ValueKind == JsonValueKind.Number && tamanhoElemento.TryGetInt32(out int tamanho)
            ? Result<int?>.Success(tamanho)
            : Result<int?>.Failure(new DomainError(FormaInvalida, "'tamanhoMaximoBytesMax', quando presente, deve ser um número inteiro."));
    }

    private static DomainError RecusaDaForma() =>
        new(FormaInvalida, "FormatosPermitidos deve ser o token QUALQUER ou um array de formatos.");
}
