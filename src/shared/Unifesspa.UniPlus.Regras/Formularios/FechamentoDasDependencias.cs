namespace Unifesspa.UniPlus.Regras.Formularios;

using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// O que um conjunto de dados alcança nas regras da definição: seguindo as dependências declaradas
/// das derivações até os dados que a definição pergunta, separa as derivações e os agregados
/// alcançados, os dados perguntados de que eles dependem e, como <see cref="Pressupostos"/>, os que
/// a definição não pergunta nem calcula — os de outra fase e os do sistema.
/// </summary>
/// <remarks>
/// O agregado sobre um grupo depende do grupo inteiro, que é perguntado. O perguntado e o agregado são
/// folhas, a menos que se diga do que eles dependem para aparecer e ser exigidos: aí o fechamento
/// segue também esses dados, até o ponto fixo.
/// </remarks>
public sealed record FechamentoDasDependencias(
    IReadOnlySet<string> Derivacoes,
    IReadOnlySet<string> Agregados,
    IReadOnlySet<string> Perguntados,
    IReadOnlyList<string> Pressupostos)
{
    /// <param name="citados">Os dados de onde o fechamento parte.</param>
    /// <param name="perguntados">Os dados que a definição pergunta, em item ou subitem.</param>
    /// <param name="derivacoes">As derivações que o fechamento pode atravessar, pelo dado derivado.</param>
    /// <param name="agregados">Os agregados que o fechamento pode alcançar, pelo dado agregado.</param>
    /// <param name="condicoes">
    /// Do que o perguntado ou o agregado alcançado depende para aparecer e ser exigido — a exibição e a
    /// obrigatoriedade do campo, ou do grupo, e a exibição da seção dele. Sem a entrada, é folha.
    /// </param>
    public static FechamentoDasDependencias De(
        IEnumerable<string> citados,
        IReadOnlySet<string> perguntados,
        IReadOnlyDictionary<string, DerivacaoDoDado> derivacoes,
        IReadOnlyDictionary<string, DefinicaoAgregado> agregados,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>>? condicoes = null)
    {
        ArgumentNullException.ThrowIfNull(citados);
        ArgumentNullException.ThrowIfNull(perguntados);
        ArgumentNullException.ThrowIfNull(derivacoes);
        ArgumentNullException.ThrowIfNull(agregados);

        HashSet<string> derivacoesAlcancadas = new(StringComparer.Ordinal);
        HashSet<string> agregadosAlcancados = new(StringComparer.Ordinal);
        HashSet<string> perguntadosAlcancados = new(StringComparer.Ordinal);
        HashSet<string> pressupostos = new(StringComparer.Ordinal);
        Queue<string> aVisitar = new(citados);
        HashSet<string> visitados = new(StringComparer.Ordinal);
        while (aVisitar.TryDequeue(out string? dado))
        {
            if (!visitados.Add(dado))
            {
                continue;
            }

            if (perguntados.Contains(dado))
            {
                perguntadosAlcancados.Add(dado);
                SeguirCondicoes(dado);
            }
            else if (derivacoes.TryGetValue(dado, out DerivacaoDoDado? derivacao))
            {
                derivacoesAlcancadas.Add(dado);
                foreach (string dependencia in derivacao.DependenciasDeclaradas)
                {
                    aVisitar.Enqueue(dependencia);
                }
            }
            else if (agregados.ContainsKey(dado))
            {
                agregadosAlcancados.Add(dado);
                SeguirCondicoes(dado);
            }
            else
            {
                pressupostos.Add(dado);
            }
        }

        return new(derivacoesAlcancadas, agregadosAlcancados, perguntadosAlcancados, [.. pressupostos.Order(StringComparer.Ordinal)]);

        void SeguirCondicoes(string dado)
        {
            foreach (string condicao in condicoes?.GetValueOrDefault(dado) ?? [])
            {
                aVisitar.Enqueue(condicao);
            }
        }
    }
}
