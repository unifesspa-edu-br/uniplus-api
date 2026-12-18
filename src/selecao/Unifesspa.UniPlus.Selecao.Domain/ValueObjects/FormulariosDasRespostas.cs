namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Collections.Frozen;

public sealed class FormulariosDasRespostas : IEquatable<FormulariosDasRespostas>
{
    private readonly FrozenDictionary<string, string> _dados;
    private readonly FrozenDictionary<string, string> _grupos;
    private readonly FrozenDictionary<string, string> _fases;

    public static FormulariosDasRespostas Vazio { get; } = new([], [], []);

    public FormulariosDasRespostas(IEnumerable<KeyValuePair<string, string>> dados,
        IEnumerable<KeyValuePair<string, string>> grupos, IEnumerable<KeyValuePair<string, string>> fases)
    {
        _dados = dados.ToFrozenDictionary(StringComparer.Ordinal);
        _grupos = grupos.ToFrozenDictionary(StringComparer.Ordinal);
        _fases = fases.ToFrozenDictionary(StringComparer.Ordinal);
    }

    public static FormulariosDasRespostas Reidratar(IEnumerable<KeyValuePair<string, string>> dados,
        IEnumerable<KeyValuePair<string, string>> grupos, IEnumerable<KeyValuePair<string, string>> fases, IEnumerable<string> retirados) =>
        new(dados, grupos, fases) { Retirados = retirados.ToFrozenSet(StringComparer.Ordinal) };

    public IReadOnlyDictionary<string, string> Dados => _dados;
    public IReadOnlyDictionary<string, string> Grupos => _grupos;
    public IReadOnlyDictionary<string, string> FasesDosFormularios => _fases;
    public IReadOnlySet<string> Retirados { get; private init; } = Array.Empty<string>().ToFrozenSet(StringComparer.Ordinal);

    internal FormulariosDasRespostas ComRetiradosDe(FormulariosDasRespostas anterior) => new(_dados, _grupos, _fases)
    {
        Retirados = anterior.Retirados.Concat(anterior._fases.Keys).Except(_fases.Keys, StringComparer.Ordinal)
            .ToFrozenSet(StringComparer.Ordinal),
    };

    /// <summary>
    /// O dado calculado já gravado que a versão não declara continua no formulário que o gravou: é o calculado depois do
    /// envio, porque uma retificação passou a citá-lo (ADR-0181), e um novo envio o conserva.
    /// </summary>
    internal FormulariosDasRespostas ComOsCalculadosGravadosDe(FormulariosDasRespostas anterior, IEnumerable<string> calculados) =>
        new(_dados.Concat(calculados.Where(c => !_dados.ContainsKey(c) && anterior._dados.ContainsKey(c))
            .Select(c => KeyValuePair.Create(c, anterior._dados[c]))), _grupos, _fases)
        {
            Retirados = Retirados,
        };

    public string? FormularioDoDado(string codigo) => _dados.GetValueOrDefault(codigo);
    public string? FormularioDoGrupo(string codigo) => _grupos.GetValueOrDefault(codigo);
    public string? FaseDoFormulario(string codigo) => _fases.GetValueOrDefault(codigo);

    public bool Equals(FormulariosDasRespostas? outro) => outro is not null
        && Iguais(_dados, outro._dados) && Iguais(_grupos, outro._grupos) && Iguais(_fases, outro._fases)
        && Retirados.SetEquals(outro.Retirados);
    public override bool Equals(object? obj) => obj is FormulariosDasRespostas outro && Equals(outro);
    public override int GetHashCode() => HashCode.Combine(_dados.Count, _grupos.Count, _fases.Count,
        Retirados.Aggregate(0, static (hash, codigo) => hash ^ StringComparer.Ordinal.GetHashCode(codigo)));
    private static bool Iguais(FrozenDictionary<string, string> primeiro, FrozenDictionary<string, string> segundo) =>
        primeiro.Count == segundo.Count && primeiro.All(par => segundo.TryGetValue(par.Key, out string? valor) && par.Value == valor);
}
