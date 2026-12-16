namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As modalidades oferecidas que uma condição de etapa pode alcançar.</summary>
public sealed class PublicoDeModalidadesDaEtapa
{
    private PublicoDeModalidadesDaEtapa(IEnumerable<string> modalidades) => Modalidades = Array.AsReadOnly(modalidades.ToArray());

    public IReadOnlyList<string> Modalidades { get; }

    public bool Impossivel => Modalidades.Count == 0;

    /// <summary>O dado da convocação passa a representar a modalidade quando já é conhecido na fase da etapa.</summary>
    public static string DadoDaModalidade(ConhecimentoDosDados conhecimento, PontoDeUso ponto)
    {
        ArgumentNullException.ThrowIfNull(conhecimento);
        return conhecimento.NoPonto("MODALIDADE_CONVOCACAO", ponto) == ConhecimentoDoDadoNoPonto.Conhecido
            ? "MODALIDADE_CONVOCACAO" : ModalidadeDoCandidato.Dado;
    }

    /// <summary>Projeta a possibilidade da condição, sem avaliar a passagem de uma pessoa pela etapa.</summary>
    public static PublicoDeModalidadesDaEtapa Calcular(
        PredicadoDnf condicao, IReadOnlyList<string> modalidadesOferecidas, string dadoDaModalidade,
        IReadOnlyDictionary<string, DadoDoCandidatoCitado> catalogo)
    {
        ArgumentNullException.ThrowIfNull(condicao);
        ArgumentNullException.ThrowIfNull(modalidadesOferecidas);
        ArgumentException.ThrowIfNullOrWhiteSpace(dadoDaModalidade);
        ArgumentNullException.ThrowIfNull(catalogo);
        return new(modalidadesOferecidas.Distinct(StringComparer.Ordinal).Where(modalidade =>
            condicao.Clausulas.Any(clausula => AlternativaPossivel(clausula, modalidade, dadoDaModalidade, catalogo))));
    }

    private static bool AlternativaPossivel(ClausulaDnf clausula, string modalidade, string dadoDaModalidade,
        IReadOnlyDictionary<string, DadoDoCandidatoCitado> catalogo) =>
        clausula.Condicoes.GroupBy(static condicao => condicao.Dado, StringComparer.Ordinal).All(grupo =>
            DadoPossivel(grupo, modalidade, dadoDaModalidade, catalogo));

    private static bool DadoPossivel(IGrouping<string, CondicaoDnf> grupo, string modalidade, string dadoDaModalidade,
        IReadOnlyDictionary<string, DadoDoCandidatoCitado> catalogo)
    {
        ClausulaDnf comparacoes = ClausulaDnf.Criar([.. grupo]).Value!;
        if (!catalogo.TryGetValue(grupo.Key, out DadoDoCandidatoCitado? citado)) return false;
        if (string.Equals(grupo.Key, dadoDaModalidade, StringComparison.Ordinal))
            return Avaliar(comparacoes, grupo.Key, JsonSerializer.SerializeToElement(modalidade));
        DadoDoCatalogo dado = citado.Dado;
        IEnumerable<JsonElement>? valores = dado.Cardinalidade == QuantidadeDeValores.ValorUnico ? Valores(dado) : null;
        return valores is null ? Validar(comparacoes, dado) : valores.Any(valor => Avaliar(comparacoes, grupo.Key, valor));
    }

    private static IEnumerable<JsonElement>? Valores(DadoDoCatalogo dado) => dado switch
    {
        { Dominio: TipoDoDado.SimOuNao } => [JsonSerializer.SerializeToElement(false), JsonSerializer.SerializeToElement(true)],
        { Dominio: TipoDoDado.Opcao, FonteValores: FonteValoresDado.Catalogo or FonteValoresDado.TiposDeDeficiencia } =>
            dado.Valores.Where(static valor => valor.Ativo).Select(static valor => JsonSerializer.SerializeToElement(valor.Codigo)),
        _ => null,
    };

    private static bool Avaliar(ClausulaDnf comparacoes, string dado, JsonElement valor) =>
        comparacoes.Avaliar(new Dictionary<string, DadoResolvido>(StringComparer.Ordinal) { [dado] = DadoResolvido.Resolvido(valor) }) == Ternario.Verdadeiro;

    private static bool Validar(ClausulaDnf comparacoes, DadoDoCatalogo dado)
    {
        DescritorDadoCandidato? descritor = Descritor(dado);
        if (descritor is null) return false;
        Dictionary<string, DescritorDadoCandidato> vocabulario = new(StringComparer.Ordinal) { [dado.Codigo] = descritor };
        Dictionary<string, DominioDeValores> dominios = new(StringComparer.Ordinal) { [dado.Codigo] = DominioDeValores.PorFormato(static _ => true) };
        return PredicadoDnfValidador.Validar(PredicadoDnf.CriarDeCondicoesAgrupadas([.. comparacoes.Condicoes.Select(static c => (0, c))]).Value!,
            vocabulario, dominiosDinamicos: dominios).IsSuccess;
    }

    internal static DescritorDadoCandidato? Descritor(DadoDoCatalogo dado)
    {
        TipoDominioDado? tipo = dado switch
        {
            { Dominio: TipoDoDado.SimOuNao } => TipoDominioDado.Booleano,
            { Dominio: TipoDoDado.Numerico } => TipoDominioDado.Numerico,
            { Dominio: TipoDoDado.Opcao, FonteValores: FonteValoresDado.Catalogo or FonteValoresDado.TiposDeDeficiencia } => TipoDominioDado.CategoricoEstatico,
            { Dominio: TipoDoDado.Opcao, FonteValores: not null } => TipoDominioDado.CategoricoDinamico,
            _ => null,
        };
        if (tipo is null) return null;
        string[]? valores = tipo == TipoDominioDado.CategoricoEstatico ? [.. dado.Valores.Where(static valor => valor.Ativo).Select(static valor => valor.Codigo)] : null;
        return DescritorDadoCandidato.Criar(dado.Codigo, tipo.Value, valores).Value;
    }
}
