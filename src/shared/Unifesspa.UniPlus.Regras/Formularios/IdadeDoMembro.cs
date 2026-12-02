namespace Unifesspa.UniPlus.Regras.Formularios;

using System.Collections.Frozen;
using System.Text.Json;

public sealed record RespostaCalculadaComData(JsonElement Resposta, DateOnly Referencia);

public static class IdadeDoMembro
{
    public const string Nascimento = "DATA_NASCIMENTO_MEMBRO_FAMILIA";
    public const string Idade = "IDADE_MEMBRO_FAMILIA";
    public const string Maioridade = "MAIOR_IDADE_MEMBRO_FAMILIA";

    public static bool EhCalculado(string codigo) => codigo is Idade or Maioridade;

    public static int AnosCompletos(DateOnly nascimento, DateOnly referencia)
    {
        int anos = referencia.Year - nascimento.Year;
        return nascimento.AddYears(anos) > referencia ? anos - 1 : anos;
    }

    internal static FrozenDictionary<string, RespostaCalculadaComData> Calcular(DateOnly? nascimento,
        IReadOnlyDictionary<string, DateOnly> referencias, OcorrenciaRespondida ocorrencia)
    {
        Dictionary<string, RespostaCalculadaComData> calculadas = new(StringComparer.Ordinal);
        if (nascimento is not { } dia) return FrozenDictionary<string, RespostaCalculadaComData>.Empty;
        foreach (string codigo in referencias.Keys.Union(ocorrencia.Calculadas.Keys, StringComparer.Ordinal).Where(EhCalculado))
        {
            ocorrencia.Calculadas.TryGetValue(codigo, out RespostaCalculadaComData? gravada);
            calculadas.Add(codigo, gravada is not null && dia == ocorrencia.NascimentoNaRespostaGravada
                ? gravada : CalcularNaReferencia(codigo, dia, gravada?.Referencia ?? referencias[codigo]));
        }
        return calculadas.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static RespostaCalculadaComData CalcularNaReferencia(string codigo, DateOnly nascimento, DateOnly referencia)
    {
        int anos = AnosCompletos(nascimento, referencia);
        JsonElement resposta = codigo == Idade ? JsonSerializer.SerializeToElement(anos) : JsonSerializer.SerializeToElement(anos >= 18);
        return new(resposta, referencia);
    }
}
