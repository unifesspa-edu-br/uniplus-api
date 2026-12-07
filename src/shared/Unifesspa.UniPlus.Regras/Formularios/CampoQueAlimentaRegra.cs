namespace Unifesspa.UniPlus.Regras.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;

/// <summary>
/// Campo opcional sem resposta resolve sem valor, e todo operador sobre ele dá falso — inclusive
/// <c>DIFERENTE</c> e <c>NENHUM_DE</c> (UNI-REQ-0074). Por isso o campo cujo dado é dependência de uma
/// derivação, ou é citado por negação em qualquer regra, precisa ser obrigatório sempre que exibido:
/// sem resposta, a derivação e a negação dariam resultado que o candidato não declarou. Pelo mesmo
/// motivo, o grupo repetível cujo campo alimenta um agregado precisa ser obrigatório sempre, ele e o
/// campo: grupo ou campo sem resposta faria o agregado dizer que nenhum membro tem o valor. O campo
/// com impedimento também: em branco, o impedimento nunca se cumpriria. A mesma regra vale no
/// processo e no modelo.
/// </summary>
public static class CampoQueAlimentaRegra
{
    /// <summary>
    /// Os dados que alimentam regra: toda dependência de derivação — o que já cobre o dado citado por
    /// negação por meio de um derivado —, todo dado citado por negação e o de todo campo com impedimento.
    /// </summary>
    public static HashSet<string> Dados(
        IEnumerable<string> dependenciasDasDerivacoes, IEnumerable<(string Dado, Operador Operador)> condicoes, IEnumerable<string> comImpedimento)
    {
        ArgumentNullException.ThrowIfNull(dependenciasDasDerivacoes);
        ArgumentNullException.ThrowIfNull(condicoes);
        ArgumentNullException.ThrowIfNull(comImpedimento);

        return new(
            dependenciasDasDerivacoes
                .Concat(condicoes.Where(static c => c.Operador is Operador.Diferente or Operador.NenhumDe).Select(static c => c.Dado))
                .Concat(comImpedimento),
            StringComparer.Ordinal);
    }

    /// <summary>Os itens, na ordem dada, que alimentam regra sem ser obrigatórios sempre.</summary>
    public static IReadOnlyList<DomainError> Opcionais(
        IEnumerable<(string DadoCodigo, TipoObrigatoriedade Obrigatoriedade)> itens, IReadOnlySet<string> alimentamRegra)
    {
        ArgumentNullException.ThrowIfNull(itens);
        ArgumentNullException.ThrowIfNull(alimentamRegra);

        return [.. itens
            .Where(i => i.Obrigatoriedade != TipoObrigatoriedade.Sempre && alimentamRegra.Contains(i.DadoCodigo))
            .Select(static i => new DomainError(
                ItemFormularioErrorCodes.OpcionalQueAlimentaRegra,
                $"O campo '{i.DadoCodigo}' alimenta uma derivação, um agregado, uma condição de negação ou um impedimento e precisa ser obrigatório sempre que exibido."))
            ];
    }

    /// <summary>Os campos e grupos opcionais que alimentam agregados, na ordem dada.</summary>
    public static IReadOnlyList<DomainError> GruposOpcionais(
        IEnumerable<(string Codigo, TipoObrigatoriedade Obrigatoriedade, IEnumerable<(string DadoCodigo, TipoObrigatoriedade Obrigatoriedade)> Campos)> grupos,
        IReadOnlySet<string> membrosQueAlimentam)
    {
        ArgumentNullException.ThrowIfNull(grupos);
        ArgumentNullException.ThrowIfNull(membrosQueAlimentam);

        return [.. grupos.SelectMany(grupo => OpcionaisDoGrupo(grupo.Codigo, grupo.Obrigatoriedade, [.. grupo.Campos], membrosQueAlimentam))];
    }

    private static List<DomainError> OpcionaisDoGrupo(
        string codigo,
        TipoObrigatoriedade obrigatoriedade,
        List<(string DadoCodigo, TipoObrigatoriedade Obrigatoriedade)> campos,
        IReadOnlySet<string> membrosQueAlimentam)
    {
        List<DomainError> recusas = [.. Opcionais(campos, membrosQueAlimentam)];
        if (obrigatoriedade != TipoObrigatoriedade.Sempre && campos.Exists(c => membrosQueAlimentam.Contains(c.DadoCodigo)))
        {
            recusas.Add(new DomainError(
                ItemFormularioErrorCodes.OpcionalQueAlimentaRegra,
                $"O grupo '{codigo}' tem campo que alimenta um agregado e precisa ser obrigatório sempre que exibido."));
        }

        return recusas;
    }
}
