namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>As modalidades oferecidas que uma condição de etapa pode alcançar.</summary>
public sealed class PublicoDeModalidadesDaEtapa
{
    private PublicoDeModalidadesDaEtapa(IEnumerable<string> modalidades) => Modalidades = Array.AsReadOnly(modalidades.ToArray());

    public IReadOnlyList<string> Modalidades { get; }

    public bool Impossivel => Modalidades.Count == 0;

    /// <summary>Projeta a possibilidade da condição, sem avaliar a passagem de uma pessoa pela etapa.</summary>
    public static PublicoDeModalidadesDaEtapa Calcular(
        PredicadoDnf condicao, IReadOnlyList<string> modalidadesOferecidas, string dadoDaModalidade,
        IReadOnlyDictionary<string, DescritorDadoCandidato> catalogo, IReadOnlySet<string> dadosDeValorUnico,
        IReadOnlyDictionary<string, DominioDeValores> dominiosDinamicos)
    {
        ArgumentNullException.ThrowIfNull(condicao);
        ArgumentNullException.ThrowIfNull(modalidadesOferecidas);
        ArgumentException.ThrowIfNullOrWhiteSpace(dadoDaModalidade);
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(dadosDeValorUnico);
        ArgumentNullException.ThrowIfNull(dominiosDinamicos);
        return new(modalidadesOferecidas.Distinct(StringComparer.Ordinal).Where(modalidade =>
            condicao.Clausulas.Any(clausula => AlternativaPossivel(clausula, modalidade, dadoDaModalidade, catalogo, dadosDeValorUnico, dominiosDinamicos))));
    }

    private static bool AlternativaPossivel(ClausulaDnf clausula, string modalidade, string dadoDaModalidade,
        IReadOnlyDictionary<string, DescritorDadoCandidato> catalogo, IReadOnlySet<string> dadosDeValorUnico,
        IReadOnlyDictionary<string, DominioDeValores> dominiosDinamicos) =>
        clausula.Condicoes.GroupBy(static condicao => condicao.Dado, StringComparer.Ordinal).All(grupo =>
            DadoPossivel(grupo, modalidade, dadoDaModalidade, catalogo, dadosDeValorUnico, dominiosDinamicos));

    private static bool DadoPossivel(IGrouping<string, CondicaoDnf> grupo, string modalidade, string dadoDaModalidade,
        IReadOnlyDictionary<string, DescritorDadoCandidato> catalogo, IReadOnlySet<string> dadosDeValorUnico,
        IReadOnlyDictionary<string, DominioDeValores> dominiosDinamicos)
    {
        ClausulaDnf comparacoes = ClausulaDnf.Criar([.. grupo]).Value!;
        if (string.Equals(grupo.Key, dadoDaModalidade, StringComparison.Ordinal))
            return Avaliar(comparacoes, grupo.Key, JsonSerializer.SerializeToElement(modalidade));
        if (!catalogo.TryGetValue(grupo.Key, out DescritorDadoCandidato? descritor)) return false;
        IEnumerable<JsonElement>? valores = dadosDeValorUnico.Contains(grupo.Key) ? Valores(descritor, dominiosDinamicos) : null;
        return valores is null ? Validar(comparacoes, catalogo, dominiosDinamicos) : valores.Any(valor => Avaliar(comparacoes, grupo.Key, valor));
    }

    private static IEnumerable<JsonElement>? Valores(DescritorDadoCandidato descritor, IReadOnlyDictionary<string, DominioDeValores> dominios) =>
        descritor.TipoDominio switch
        {
            TipoDominioDado.Booleano => [JsonSerializer.SerializeToElement(false), JsonSerializer.SerializeToElement(true)],
            TipoDominioDado.CategoricoEstatico => descritor.ValoresDominio!.Select(static valor => JsonSerializer.SerializeToElement(valor)),
            TipoDominioDado.CategoricoDinamico when dominios.TryGetValue(descritor.Codigo, out DominioDeValores? dominio) && dominio.Valores is not null =>
                dominio.Valores.Select(static valor => JsonSerializer.SerializeToElement(valor)),
            _ => null,
        };

    private static bool Avaliar(ClausulaDnf comparacoes, string dado, JsonElement valor) =>
        comparacoes.Avaliar(new Dictionary<string, DadoResolvido>(StringComparer.Ordinal) { [dado] = DadoResolvido.Resolvido(valor) }) == Ternario.Verdadeiro;

    private static bool Validar(ClausulaDnf comparacoes, IReadOnlyDictionary<string, DescritorDadoCandidato> catalogo,
        IReadOnlyDictionary<string, DominioDeValores> dominios) =>
        PredicadoDnfValidador.Validar(PredicadoDnf.CriarDeCondicoesAgrupadas([.. comparacoes.Condicoes.Select(static c => (0, c))]).Value!, catalogo, dominiosDinamicos: dominios).IsSuccess;
}
