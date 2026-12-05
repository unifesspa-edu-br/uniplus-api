namespace Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Um dado calculado e as informações do catálogo necessárias ao modelo.</summary>
public sealed record DadoCalculadoDoCatalogo(string Codigo, string Nome, string PontoDeResolucao, IReadOnlyCollection<string> Dependencias);

/// <summary>Os dados calculados do catálogo e suas dependências.</summary>
public sealed class DadosCalculadosDoCatalogo
{
    private readonly IReadOnlyDictionary<string, DadoCalculadoDoCatalogo> _dados;

    private DadosCalculadosDoCatalogo(IEnumerable<DadoCalculadoDoCatalogo> dados)
    {
        _dados = dados.ToDictionary(static dado => dado.Codigo, StringComparer.Ordinal);
        Dependencias = _dados.Values.Where(static dado => dado.Dependencias.Count > 0)
            .ToDictionary(static dado => dado.Codigo, static dado => dado.Dependencias, StringComparer.Ordinal);
        SemDependenciasDeclaradas = _dados.Values.Where(static dado => dado.Dependencias.Count == 0)
            .Select(static dado => dado.Codigo).ToHashSet(StringComparer.Ordinal);
    }

    public static DadosCalculadosDoCatalogo Nenhum { get; } = new([]);
    public IReadOnlyDictionary<string, IReadOnlyCollection<string>> Dependencias { get; }
    public IReadOnlySet<string> SemDependenciasDeclaradas { get; }

    public static DadosCalculadosDoCatalogo De(IEnumerable<DadoCandidato> dados) =>
        De(dados.Select(static dado => (dado.Codigo, dado.Nome, dado.PontoResolucao, dado.Binding, dado.RegrasPadrao)));

    public static DadosCalculadosDoCatalogo De(IEnumerable<(string Codigo, string Nome, string Ponto, string Vinculo, IReadOnlyList<RegraDerivacao> Regras)> dados) =>
        new(dados.Where(static dado => !VinculoDeDado.Usa(dado.Vinculo, MecanismoDoVinculo.CampoFormulario))
            .Select(static dado => new DadoCalculadoDoCatalogo(dado.Codigo, dado.Nome, dado.Ponto, DependenciasDe(dado.Codigo, dado.Vinculo, dado.Regras))));

    public static DadosCalculadosDoCatalogo De(IEnumerable<DadoCalculadoDoCatalogo> dados) => new(dados);

    public DadoCalculadoDoCatalogo? Buscar(string codigo) => _dados.GetValueOrDefault(codigo);

    public bool ConhecidoNaInscricao(string dado) => ConhecidoNaInscricao(dado, new HashSet<string>(StringComparer.Ordinal));

    private bool ConhecidoNaInscricao(string dado, HashSet<string> visitados) =>
        !visitados.Add(dado) || !_dados.TryGetValue(dado, out DadoCalculadoDoCatalogo? calculado)
        || (calculado.PontoDeResolucao == PontoDeResolucaoDaInscricao.Codigo
            && calculado.Dependencias.All(dependencia => ConhecidoNaInscricao(dependencia, visitados)));

    private static IReadOnlyCollection<string> DependenciasDe(string codigo, string vinculo, IReadOnlyList<RegraDerivacao> regras)
    {
        if (VinculoDeDado.Usa(vinculo, MecanismoDoVinculo.RegraDeDerivacao))
        {
            return [.. regras.SelectMany(static regra => regra.DadosCitados).Distinct(StringComparer.Ordinal)];
        }

        if (VinculoDeDado.Usa(vinculo, MecanismoDoVinculo.AtributoCandidato))
        {
            return DerivadosDoSistema.Dependencias.TryGetValue(codigo, out IReadOnlyList<string>? dependencias) ? dependencias : [];
        }

        return VinculoDeDado.Nomeado(vinculo, MecanismoDoVinculo.ResumoDeGrupo) is { } membro ? [membro] : [];
    }
}
