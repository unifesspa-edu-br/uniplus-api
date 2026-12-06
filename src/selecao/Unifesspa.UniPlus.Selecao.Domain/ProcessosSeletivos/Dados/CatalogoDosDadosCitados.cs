namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// A visão do catálogo dos dados citados pelo processo (UNI-REQ-0078), tal como a cópia congelada com ele:
/// o código da fase do cronograma em que cada dado fica conhecido, os dados declarados, que só existem se
/// algum formulário os coleta ou se a importação do resultado os traz, e, para cada dado derivado, os dados de que o valor dele depende. O dado que
/// não é declarado nem tem formulário produtor é resolvido pelo sistema na fase do catálogo. Alterar o cadastro de dados depois da cópia não muda esta visão.
/// </summary>
public sealed record CatalogoDosDadosCitados(
    IReadOnlyDictionary<string, string> FaseDoCatalogoPorDado,
    IReadOnlyCollection<string> DadosDeclarados,
    IReadOnlyDictionary<string, IReadOnlyCollection<string>> DependenciasDosDerivados)
{
    /// <summary>O catálogo sem nenhum dado situado: a conferência vale só pelo que os formulários coletam e pelo cronograma.</summary>
    public static CatalogoDosDadosCitados Vazio { get; } = new(
        new Dictionary<string, string>(StringComparer.Ordinal), [], new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal));

    /// <summary>Os dados de integração externa: valor trazido de sistema externo, sem a imunidade da publicação, e por isso fora das regras dos formulários (UNI-REQ-0089).</summary>
    public IReadOnlyCollection<string> DadosDeIntegracao { get; init; } = [];

    /// <summary>Os dados que exigem regra de cálculo ou cálculo do sistema.</summary>
    public IReadOnlyCollection<string> DadosQueExigemCalculo { get; init; } = [];

    /// <summary>Os dados de origem calculada no catálogo.</summary>
    public IReadOnlyCollection<string> DadosCalculados { get; init; } = [];

    /// <summary>Dados calculados que o processo não precisa calcular por regra, como os produzidos pela classificação.</summary>
    internal IEnumerable<string> CalculadosSemRespostaNemRegraDoProcesso(IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes) =>
        DadosCalculados.Where(dado => !derivacoes.ContainsKey(dado) && !DadosQueExigemCalculo.Contains(dado));

    /// <summary>Indica se falta cálculo para o dado no processo.</summary>
    public bool ProcessoNaoCalcula(string dado) => DadosQueExigemCalculo.Contains(dado) && !DependenciasDosDerivados.ContainsKey(dado);

    internal CatalogoDosDadosCitados ComAsDerivacoesDoProcesso(IEnumerable<ConfiguracaoDerivacaoDado> derivacoes)
    {
        Dictionary<string, IReadOnlyCollection<string>> dependencias = new(DependenciasDosDerivados, StringComparer.Ordinal);
        foreach (ConfiguracaoDerivacaoDado regra in derivacoes)
        {
            IEnumerable<string> existentes = dependencias.GetValueOrDefault(regra.CodigoDado) ?? [];
            dependencias[regra.CodigoDado] = [.. existentes.Concat(regra.DadosCitados).Distinct(StringComparer.Ordinal)];
        }

        return this with { DependenciasDosDerivados = dependencias };
    }

    /// <summary>O dado "veio na importação" de cada dado básico importável, com os dados que formam o dado (UNI-REQ-0151).</summary>
    public IReadOnlyCollection<PresencaNaImportacao> PresencasNaImportacao { get; init; } = [];
}
