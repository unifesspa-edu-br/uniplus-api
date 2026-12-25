namespace Unifesspa.UniPlus.Regras.Services;

/// <summary>
/// Os dados que o sistema calcula de atributos da pessoa candidata e os dados de que cada um depende
/// (ADR-0136, UNI-REQ-0075): a faixa etária, da data de nascimento; a UF e o município de
/// residência, do endereço residencial. As dependências são do mecanismo que calcula o dado, e não
/// do administrador; o catálogo as calcula na leitura. A renda per capita fica de fora: depende da
/// renda dos membros da família, que ainda não é dado do catálogo, e por isso não é citável em
/// regra do formulário.
/// </summary>
public static class DerivadosDoSistema
{
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Dependencias { get; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["FAIXA_ETARIA"] = ["DATA_NASCIMENTO"],
            ["IDADE_NA_DATA_DO_ENVIO"] = ["DATA_NASCIMENTO"],
            ["IDADE_NO_ENVIO_DA_HABILITACAO"] = ["DATA_NASCIMENTO"],
            ["IDADE_MEMBRO_FAMILIA"] = ["DATA_NASCIMENTO_MEMBRO_FAMILIA"],
            ["MAIOR_IDADE_MEMBRO_FAMILIA"] = ["IDADE_MEMBRO_FAMILIA"],
            ["MODALIDADE_SEGUNDA_OPCAO"] = ["MODALIDADE"],
            ["UF_RESIDENCIA"] = ["ENDERECO_RESIDENCIAL"],
            ["MUNICIPIO_RESIDENCIA"] = ["ENDERECO_RESIDENCIAL"],
        };

    public static IReadOnlyList<string> CalculadosPorOpcaoDeCurso { get; } = ["MODALIDADE_SEGUNDA_OPCAO"];

    public static IReadOnlyList<string> DadosQueDependemDeData { get; } =
        ["FAIXA_ETARIA", "IDADE_MEMBRO_FAMILIA", "MAIOR_IDADE_MEMBRO_FAMILIA"];

    public static bool PodeSerCalculado(string dado, Func<string, bool> dadoConhecido)
    {
        ArgumentNullException.ThrowIfNull(dadoConhecido);
        return dadoConhecido(dado) || (Dependencias.TryGetValue(dado, out IReadOnlyList<string>? dependencias)
            && dependencias.All(d => PodeSerCalculado(d, dadoConhecido)));
    }

    /// <summary>As dependências por ocorrência dos dados calculados de membro.</summary>
    public static IEnumerable<string> DependenciasDoMembro(string dado) =>
        dado is "IDADE_MEMBRO_FAMILIA" or "MAIOR_IDADE_MEMBRO_FAMILIA"
            ? Dependencias[dado].SelectMany(DependenciasDoMembro)
            : [dado];

    /// <summary>
    /// As derivações que o grafo do formulário confere: as dadas, por regra, e as dos derivados do
    /// sistema, conhecidos quando as dependências deles são.
    /// </summary>
    public static Dictionary<string, IReadOnlyCollection<string>> ComAsDoSistema(
        IEnumerable<KeyValuePair<string, IReadOnlyCollection<string>>> derivacoes)
    {
        ArgumentNullException.ThrowIfNull(derivacoes);
        Dictionary<string, IReadOnlyCollection<string>> todas = new(derivacoes, StringComparer.Ordinal);
        foreach ((string derivado, IReadOnlyList<string> dependencias) in Dependencias)
        {
            todas.TryAdd(derivado, dependencias);
        }

        return todas;
    }
}
