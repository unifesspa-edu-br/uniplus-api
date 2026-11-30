namespace Unifesspa.UniPlus.Regras.Formularios;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Parâmetros de conferência de uma resposta de escolha.</summary>
public sealed record LimitesDasEscolhas(bool Multivalorado, IReadOnlySet<string>? Oferta, bool ConferirRepeticao, int? Minimo, int? Maximo, bool Envio);

/// <summary>Conferência compartilhada das escolhas, preservando as posições recebidas.</summary>
public static class ConferenciaDasEscolhas
{
    public const int CodigoMaxLength = 60;

    public static bool FormaAceita(JsonElement valor, bool multivalorado) => (valor.ValueKind == JsonValueKind.Array) == multivalorado;

    public static bool Aceita(JsonElement valor, bool multivalorado) => multivalorado
        ? valor.ValueKind == JsonValueKind.Array && valor.EnumerateArray().All(AceitaOpcao)
        : AceitaOpcao(valor);

    private static bool AceitaOpcao(JsonElement valor) => valor.ValueKind == JsonValueKind.String
        && valor.GetString() is { Length: > 0 and <= CodigoMaxLength };

    public static IReadOnlyList<FieldError> Conferir(string campo, IReadOnlyList<string> escolhas, LimitesDasEscolhas limites)
    {
        ArgumentNullException.ThrowIfNull(escolhas);
        ArgumentNullException.ThrowIfNull(limites);
        List<FieldError> recusas = [];
        recusas.AddRange(ForaDaOferta(campo, escolhas, limites));
        recusas.AddRange(Repetidas(campo, escolhas, limites));
        if (limites.Multivalorado && limites.Envio && AbaixoDoMinimo(escolhas.Count, limites.Minimo))
            recusas.Add(RecusaDoMinimo(campo));
        if (limites.Multivalorado && limites.Maximo is int maxima && escolhas.Count > maxima)
            recusas.Add(new(campo, new(CodigosDasEscolhas.QuantidadeAcimaDoMaximo, "A quantidade de escolhas supera o máximo permitido para este dado.")));
        return recusas;
    }

    private static IEnumerable<FieldError> ForaDaOferta(string campo, IReadOnlyList<string> escolhas, LimitesDasEscolhas limites)
    {
        if (limites.Oferta is null) yield break;
        for (int i = 0; i < escolhas.Count; i++)
            if (!limites.Oferta.Contains(escolhas[i]))
                yield return new(limites.Multivalorado ? $"{campo}[{i}]" : campo, new(CodigosDasEscolhas.OpcaoNaoPermitida, "Escolha uma das opções aceitas para esta inscrição."));
    }

    private static IEnumerable<FieldError> Repetidas(string campo, IReadOnlyList<string> escolhas, LimitesDasEscolhas limites)
    {
        if (!limites.Multivalorado || !limites.ConferirRepeticao) yield break;
        HashSet<string> vistas = new(StringComparer.Ordinal);
        for (int i = 0; i < escolhas.Count; i++)
            if (!vistas.Add(escolhas[i]))
                yield return new($"{campo}[{i}]", new(CodigosDasEscolhas.ValorRepetido, "Cada opção deve ser informada uma única vez."));
    }

    public static bool AbaixoDoMinimo(int quantidade, int? minimo) => quantidade > 0 && quantidade < minimo;

    public static FieldError RecusaDoMinimo(string campo) =>
        new(campo, new(CodigosDasEscolhas.QuantidadeAbaixoDoMinimo, "Informe a quantidade mínima de escolhas exigida para este dado."));
}
