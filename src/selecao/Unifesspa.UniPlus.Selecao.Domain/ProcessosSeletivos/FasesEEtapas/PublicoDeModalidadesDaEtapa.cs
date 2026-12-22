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
public sealed record PublicoDeModalidadesDaEtapa
{
    private PublicoDeModalidadesDaEtapa(IEnumerable<string> modalidades) => Modalidades = Array.AsReadOnly(modalidades.ToArray());

    public IReadOnlyList<string> Modalidades { get; }

    public bool Impossivel => Modalidades.Count == 0;

    /// <summary>O dado da convocação passa a representar a modalidade quando já é conhecido na fase da etapa.</summary>
    public static string DadoDaModalidade(ConhecimentoDosDados conhecimento, PontoDeUso ponto)
    {
        ArgumentNullException.ThrowIfNull(conhecimento);
        return conhecimento.NoPonto(ModalidadeDoCandidato.DadoDaConvocacao, ponto) == ConhecimentoDoDadoNoPonto.Conhecido
            ? ModalidadeDoCandidato.DadoDaConvocacao : ModalidadeDoCandidato.Dado;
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
        return DadoPossivel(comparacoes, grupo.Key, modalidade, dadoDaModalidade, citado.Dado);
    }

    private static bool DadoPossivel(ClausulaDnf comparacoes, string codigo, string modalidade, string dadoDaModalidade, DadoDoCatalogo dado)
    {
        if (dado.Cardinalidade == QuantidadeDeValores.VariosValores && !MultivaloradoPossivel(comparacoes)) return false;
        if (string.Equals(codigo, dadoDaModalidade, StringComparison.Ordinal))
            return dado.Cardinalidade == QuantidadeDeValores.VariosValores
                ? ModalidadeMultivaloradaPossivel(comparacoes, codigo, modalidade)
                : Avaliar(comparacoes, codigo, JsonSerializer.SerializeToElement(modalidade));
        IEnumerable<JsonElement>? valores = dado.Cardinalidade == QuantidadeDeValores.ValorUnico ? Valores(dado) : null;
        if (valores is not null) return valores.Any(valor => Avaliar(comparacoes, codigo, valor));
        if (!Validar(comparacoes, dado)) return false;
        if (dado.Dominio == TipoDoDado.Numerico) return NumericoPossivel(comparacoes);
        return dado.Cardinalidade != QuantidadeDeValores.ValorUnico || CategoricoPossivel(comparacoes, codigo);
    }

    private static bool MultivaloradoPossivel(ClausulaDnf comparacoes)
    {
        HashSet<string> excluidos = new(comparacoes.Condicoes
            .Where(static condicao => condicao.Operador is Operador.Diferente or Operador.NenhumDe)
            .SelectMany(ValoresDaComparacao), StringComparer.Ordinal);
        return comparacoes.Condicoes.Where(static condicao => condicao.Operador is Operador.Igual or Operador.AlgumDe)
            .All(condicao => ValoresDaComparacao(condicao).Any(valor => !excluidos.Contains(valor)));
    }

    private static IEnumerable<string> ValoresDaComparacao(CondicaoDnf condicao) =>
        (condicao.Operador is Operador.AlgumDe or Operador.NenhumDe ? condicao.Valor.EnumerateArray().ToArray() : [condicao.Valor])
            .Select(static valor => valor.ValueKind == JsonValueKind.String ? valor.GetString()! : valor.GetRawText());

    private static bool ModalidadeMultivaloradaPossivel(ClausulaDnf comparacoes, string dado, string modalidade)
    {
        JsonElement valor = JsonSerializer.SerializeToElement(modalidade);
        CondicaoDnf[] exigidas = [.. comparacoes.Condicoes.Where(static c => c.Operador is Operador.Igual or Operador.AlgumDe)];
        CondicaoDnf[] excluidas = [.. comparacoes.Condicoes.Where(static c => c.Operador is Operador.Diferente or Operador.NenhumDe)];
        return exigidas.Length + excluidas.Length == comparacoes.Condicoes.Count
            && (exigidas.Length == 0 || exigidas.Any(c => Avaliar(ClausulaDnf.Criar([c]).Value!, dado, valor)))
            && excluidas.All(c => Avaliar(ClausulaDnf.Criar([c]).Value!, dado, valor));
    }

    private static bool NumericoPossivel(ClausulaDnf comparacoes)
    {
        long minimo = long.MinValue;
        long maximo = long.MaxValue;
        HashSet<long> excluidos = [];
        foreach (CondicaoDnf condicao in comparacoes.Condicoes)
        {
            long valor = condicao.Valor.GetInt64();
            if (condicao.Operador is Operador.Igual or Operador.MaiorIgual) minimo = Math.Max(minimo, valor);
            if (condicao.Operador is Operador.Igual or Operador.MenorIgual) maximo = Math.Min(maximo, valor);
            if (condicao.Operador == Operador.Diferente) excluidos.Add(valor);
        }
        return minimo <= maximo && (decimal)maximo - minimo + 1 > excluidos.Count(valor => valor >= minimo && valor <= maximo);
    }

    private static bool CategoricoPossivel(ClausulaDnf comparacoes, string dado)
    {
        CondicaoDnf? restricao = comparacoes.Condicoes.FirstOrDefault(static condicao => condicao.Operador is Operador.Igual or Operador.AlgumDe);
        if (restricao is null) return true;
        IEnumerable<JsonElement> candidatos = restricao.Operador == Operador.Igual ? [restricao.Valor] : restricao.Valor.EnumerateArray();
        return candidatos.Any(valor => Avaliar(comparacoes, dado, valor));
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
            vocabulario, dominiosDinamicos: dominios, listasVaziasJaGravadas: ListasVaziasJaGravadas.Todas).IsSuccess;
    }

    internal static DescritorDadoCandidato? Descritor(DadoDoCatalogo dado)
    {
        TipoDominioDado? tipo = Classificar(dado);
        if (tipo is null) return null;
        string[]? valores = tipo == TipoDominioDado.CategoricoEstatico ? [.. dado.Valores.Where(static valor => valor.Ativo).Select(static valor => valor.Codigo)] : null;
        return DescritorDadoCandidato.Criar(dado.Codigo, tipo.Value, valores).Value;
    }

    /// <summary>O domínio avaliável de um dado do catálogo.</summary>
    public static TipoDominioDado? Classificar(DadoDoCatalogo dado) => dado switch
    {
        { Dominio: TipoDoDado.SimOuNao } => TipoDominioDado.Booleano,
        { Dominio: TipoDoDado.Numerico } => TipoDominioDado.Numerico,
        { Dominio: TipoDoDado.Opcao, FonteValores: FonteValoresDado.Catalogo or FonteValoresDado.TiposDeDeficiencia } => TipoDominioDado.CategoricoEstatico,
        { Dominio: TipoDoDado.Opcao, FonteValores: not null } => TipoDominioDado.CategoricoDinamico,
        _ => null,
    };
}
