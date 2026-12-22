namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O código SHA-256 que identifica a situação de cada pessoa candidata num cálculo: os cursos e as opções, a situação e as notas em cada um,
/// as edições do ENEM comparadas e as regras que as eliminam, com os parâmetros. Dois cálculos em que a situação da pessoa é a mesma dão o
/// mesmo resumo, ainda que o resultado das outras pessoas ou a versão do cálculo mude.
/// </summary>
/// <remarks>
/// <para>
/// Não entra o que depende das outras pessoas, como posição, empate, disputa, vaga e lista de espera. Também não entram a versão do cálculo,
/// a posição da regra na lista do processo, os identificadores do cálculo e da etapa, o motivo da escolha da edição, a área do desempate nem
/// as modalidades.
/// </para>
/// <para>
/// Os cursos e as regras entram numa ordem que não depende da ordem em que foram declarados. Os nomes dos campos e das situações fazem parte
/// do conteúdo: trocá-los muda o resumo de cálculos já feitos. O resumo é dado pessoal e não sai em resposta, mensagem nem registro.
/// </para>
/// </remarks>
public static class ResumoDaSituacaoDaInscricao
{
    // Só aumenta quando mudam os campos do resumo ou a forma de escrevê-los.
    private const int VersaoDoFormato = 1;

    // O máximo do tipo decimal: um mínimo declarado com mais casas que a nota não pode ser arredondado até ficar igual a outro.
    private const int CasasDoMinimoDaRegra = 28;

    /// <returns>Um resumo por inscrição que participa de alguma oferta de curso.</returns>
    public static IReadOnlyDictionary<Guid, string> De(ClassificacaoCalculada resultado)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        return resultado.Ofertas
            .SelectMany(static oferta => oferta.Participacoes.Select(participacao => (Curso: oferta.OfertaCursoOrigemId, Participacao: participacao)))
            .GroupBy(static item => item.Participacao.InscricaoId)
            .ToDictionary(static inscricao => inscricao.Key, static inscricao => Resumo(inscricao.OrderBy(static item => item.Curso)));
    }

    private static string Resumo(IEnumerable<(Guid Curso, ParticipacaoNaClassificacao Participacao)> participacoes) =>
        HashCanonicalComputer.ComputeSha256Hex(HashCanonicalComputer.ComputeSnapshotBytes(new JsonObject
        {
            ["versaoDoFormato"] = VersaoDoFormato,
            ["ofertas"] = new JsonArray([.. participacoes.Select(static item => Oferta(item.Curso, item.Participacao))]),
        }));

    private static JsonObject Oferta(Guid curso, ParticipacaoNaClassificacao participacao) => new()
    {
        ["oferta"] = curso,
        ["opcao"] = participacao.NumeroDaOpcao,
        ["situacao"] = participacao.Situacao.ToString(),
        ["nota"] = ResumoDoResultado.Nota(participacao.Nota?.Valor),
        ["notaSemAcrescimo"] = ResumoDoResultado.Nota(participacao.Nota?.SemAcrescimo),
        ["acrescimoAplicado"] = participacao.Nota?.AcrescimoAplicado,
        ["edicoes"] = new JsonArray([.. participacao.Edicoes.Comparadas.Select(comparada => Edicao(comparada, participacao.Edicoes.Usada))]),
    };

    private static JsonObject Edicao(EdicaoDoEnemComparada comparada, EdicaoDoEnemUsada? usada) => new()
    {
        ["edicao"] = comparada.Edicao.Edicao.Codigo,
        ["situacao"] = EdicaoComparadaNaNota.SituacaoDe(comparada).ToString(),
        ["valorComparado"] = ResumoDoResultado.Nota(comparada.ValorComparado),
        ["faltouARedacao"] = comparada.FaltouARedacao,
        ["usada"] = usada?.EhDe(comparada) == true,
        ["eliminacoes"] = new JsonArray([.. comparada.Eliminacoes.Select(Eliminacao).OrderBy(static item => item.ToJsonString(), StringComparer.Ordinal)]),
    };

    private static JsonObject Eliminacao(EliminacaoAtingida eliminacao) => new()
    {
        ["regra"] = eliminacao.Regra.Codigo,
        ["versao"] = eliminacao.Regra.Versao,
        ["parametros"] = Parametros(eliminacao.Parametros),
    };

    // O identificador da etapa pertence à versão publicada e não entra.
    private static JsonObject Parametros(ParametrosRegraEliminacao parametros) => parametros switch
    {
        ParametrosEliminacaoPorNotaMinimaNaEtapa nota => new() { ["notaMinima"] = Minimo(nota.NotaMinima) },
        ParametrosEliminacaoPorCorteEmAreaDoEnem corte => new() { ["area"] = corte.AreaCodigo, ["minimo"] = Minimo(corte.Minimo) },
        ParametrosEliminacaoPorAusenciaNaEtapa or ParametrosEliminacaoPorZeroEmAreaDoEnem or ParametrosEliminacaoPorFaltaEmDiaDeProvaDoEnem => [],
        _ => throw new InvalidOperationException("A regra de eliminação tem parâmetros que o resumo não conhece."),
    };

    private static string Minimo(decimal minimo) => HashCanonicalComputer.SerializeDecimalCanonical(minimo, CasasDoMinimoDaRegra);
}
