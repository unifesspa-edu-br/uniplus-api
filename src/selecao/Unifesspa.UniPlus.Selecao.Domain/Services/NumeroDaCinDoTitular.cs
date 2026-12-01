namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Preenche o número da CIN a partir da identidade da conta.</summary>
public static class NumeroDaCinDoTitular
{
    public static Dictionary<string, JsonElement> Aplicar(IReadOnlyDictionary<string, JsonElement> enviadas,
        IReadOnlyDictionary<string, JsonElement> gravadas, RespostasAdmitidas admitidas, TitularDaInscricao titular)
    {
        ArgumentNullException.ThrowIfNull(admitidas);
        ArgumentNullException.ThrowIfNull(titular);
        Dictionary<string, JsonElement> resultado = new(enviadas, StringComparer.Ordinal);
        resultado.Remove(ConjuntoBasicoDaInscricao.CinNumero);
        Dictionary<string, JsonElement> mescladas = PreenchimentoDoCandidato.Mesclar(gravadas, enviadas);
        if (admitidas.Definicoes.ContainsKey(ConjuntoBasicoDaInscricao.CinNumero)
            && mescladas.TryGetValue(ConjuntoBasicoDaInscricao.ItemComOpcoesConfiguraveis, out JsonElement documento)
            && documento.ValueKind == JsonValueKind.String && documento.GetString() == "CIN")
        {
            resultado[ConjuntoBasicoDaInscricao.CinNumero] = JsonSerializer.SerializeToElement(titular.Cpf.Valor);
        }
        return resultado;
    }
}
