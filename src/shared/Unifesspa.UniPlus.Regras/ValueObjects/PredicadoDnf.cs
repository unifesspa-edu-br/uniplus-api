namespace Unifesspa.UniPlus.Regras.ValueObjects;

using System.Text.Json;
using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Predicado sobre o candidato na forma normal disjuntiva — um OU de
/// <see cref="ClausulaDnf"/>, cada uma um E de <see cref="CondicaoDnf"/>
/// (ADR-0111). Compartilhado por <c>DESEMPATE_CONDICAO_SOBRE_DADO</c>
/// (via <c>ParametrosDesempatePredicadoDado</c>) e pelos consumidores
/// <c>CondicaoGatilho</c> e <c>CampoFormulario.CondicaoExibicao</c>.
/// </summary>
/// <remarks>
/// Zero cláusulas é um estado <b>estruturalmente válido</b> de construção —
/// não é erro — mas <see cref="Avaliar"/> retorna <see cref="Ternario.Falso"/>
/// para qualquer candidato nesse caso: um predicado sem cláusula nunca casa
/// com ninguém (estado estrutural, não ausência de dado — não se confunde com
/// <see cref="Ternario.Indeterminado"/>).
/// </remarks>
public sealed record PredicadoDnf
{
    private PredicadoDnf(IReadOnlyList<ClausulaDnf> clausulas, IReadOnlyList<CondicaoNaPosicao>? posicoes = null)
    {
        Clausulas = Array.AsReadOnly([.. clausulas]);
        NasPosicoes = Array.AsReadOnly<CondicaoNaPosicao>(posicoes is null
            ? [.. Clausulas.SelectMany((clausula, c) => clausula.Condicoes.Select((condicao, i) => new CondicaoNaPosicao(c, i, condicao)))]
            : [.. posicoes]);
    }

    /// <summary>O predicado sem cláusula: a regra de derivação incondicional, a âncora.</summary>
    public static PredicadoDnf SemClausula { get; } = new([]);

    public IReadOnlyList<ClausulaDnf> Clausulas { get; }

    /// <summary>As condições com suas posições na entrada.</summary>
    [JsonIgnore]
    public IReadOnlyList<CondicaoNaPosicao> NasPosicoes { get; }

    public bool Equals(PredicadoDnf? outro) => outro is not null && EqualityComparer<IReadOnlyList<ClausulaDnf>>.Default.Equals(Clausulas, outro.Clausulas);

    public override int GetHashCode() => HashCode.Combine(typeof(PredicadoDnf), Clausulas);

    /// <summary>Os códigos de dado citados pelas condições, sem repetição, na ordem em que aparecem.</summary>
    public IReadOnlyCollection<string> DadosCitados =>
        [.. Clausulas
            .SelectMany(static c => c.Condicoes)
            .Select(static cond => cond.Dado)
            .Distinct(StringComparer.Ordinal)];

    /// <summary>
    /// Se o outro predicado tem as mesmas cláusulas, na mesma ordem, com as mesmas condições. É a
    /// igualdade de conteúdo: o valor da condição é comparado como JSON, não pela referência.
    /// </summary>
    public bool MesmoConteudo(PredicadoDnf outro)
    {
        ArgumentNullException.ThrowIfNull(outro);
        return Clausulas.Count == outro.Clausulas.Count
            && Clausulas.Zip(outro.Clausulas).All(static par =>
                par.First.Condicoes.Count == par.Second.Condicoes.Count
                && par.First.Condicoes.Zip(par.Second.Condicoes).All(static c =>
                    string.Equals(c.First.Dado, c.Second.Dado, StringComparison.Ordinal)
                    && c.First.Operador == c.Second.Operador
                    && JsonElement.DeepEquals(c.First.Valor, c.Second.Valor)));
    }

    /// <summary>
    /// Agrupa condições por ordinal de cláusula (o formato bruto que
    /// <c>CondicaoGatilho</c> — linhas relacionais com coluna <c>clausula</c>
    /// — produz), ordenando as cláusulas resultantes por ordinal ascendente
    /// para determinismo. Ordinais ausentes não geram cláusulas vazias — a
    /// avaliação percorre só os ordinais efetivamente presentes. Uma
    /// sequência de entrada vazia produz um <see cref="PredicadoDnf"/> com
    /// zero cláusulas (sucesso, não falha).
    /// </summary>
    public static Result<PredicadoDnf> CriarDeCondicoesAgrupadas(
        IReadOnlyList<(int Clausula, CondicaoDnf Condicao)> linhas)
    {
        ArgumentNullException.ThrowIfNull(linhas);

        List<ClausulaDnf> clausulas = [];
        Result resultado = AdicionarClausulas(linhas, clausulas);
        if (resultado.IsFailure)
        {
            return Result<PredicadoDnf>.Failure(resultado.Error!);
        }

        return Result<PredicadoDnf>.Success(new PredicadoDnf(clausulas));
    }

    internal static PredicadoDnf DasCondicoesAceitas(IReadOnlyList<CondicaoNaPosicao> condicoes)
    {
        List<ClausulaDnf> clausulas = [];
        (int Clausula, CondicaoDnf Condicao)[] linhas = condicoes.Select(static c => (c.Clausula, c.Condicao)).ToArray();
        Result resultado = AdicionarClausulas(linhas, clausulas);
        if (resultado.IsFailure) throw new InvalidOperationException(resultado.Error!.Message);
        return new PredicadoDnf(clausulas, condicoes);
    }

    private static Result AdicionarClausulas(
        IReadOnlyList<(int Clausula, CondicaoDnf Condicao)> linhas, List<ClausulaDnf> clausulas)
    {
        foreach (IGrouping<int, (int Clausula, CondicaoDnf Condicao)> grupo in linhas
            .GroupBy(static linha => linha.Clausula)
            .OrderBy(static grupo => grupo.Key))
        {
            Result<ClausulaDnf> clausulaResult = ClausulaDnf.Criar([.. grupo.Select(static linha => linha.Condicao)]);
            if (clausulaResult.IsFailure)
            {
                return Result.Failure(clausulaResult.Error!);
            }

            clausulas.Add(clausulaResult.Value!);
        }

        return Result.Success();
    }

    /// <summary>
    /// Avalia o predicado contra os dados já resolvidos de um candidato: OU ternário
    /// sobre as cláusulas, cada uma um E ternário sobre as suas condições
    /// (<see cref="ClausulaDnf.Avaliar"/>). <see cref="Ternario.Verdadeiro"/> se qualquer
    /// cláusula for verdadeira; senão <see cref="Ternario.Indeterminado"/> se qualquer uma
    /// for indeterminada; senão <see cref="Ternario.Falso"/>. Um dado citado numa condição
    /// que não está presente em <paramref name="dadosResolvidos"/> (o processo não o
    /// coletou, ou o motor ainda não o derivou) — ou está presente com valor nulo/de tipo
    /// incoerente — nunca faz a condição avaliar como <see cref="Ternario.Falso"/>: é
    /// <see cref="Ternario.Indeterminado"/>, fail-closed — nunca lança, e o restante do
    /// predicado continua avaliável normalmente.
    /// </summary>
    public Ternario Avaliar(IReadOnlyDictionary<string, DadoResolvido> dadosResolvidos)
    {
        ArgumentNullException.ThrowIfNull(dadosResolvidos);

        return AvaliarClausulas(dadosResolvidos);
    }

    private Ternario AvaliarClausulas(IReadOnlyDictionary<string, DadoResolvido> dadosResolvidos)
    {
        bool algumaIndeterminada = false;
        foreach (ClausulaDnf clausula in Clausulas)
        {
            Ternario resultado = clausula.Avaliar(dadosResolvidos);
            if (resultado == Ternario.Verdadeiro)
            {
                return Ternario.Verdadeiro;
            }

            algumaIndeterminada |= resultado == Ternario.Indeterminado;
        }

        return algumaIndeterminada ? Ternario.Indeterminado : Ternario.Falso;
    }
}
