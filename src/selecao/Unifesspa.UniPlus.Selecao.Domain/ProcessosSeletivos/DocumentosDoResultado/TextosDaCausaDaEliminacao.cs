namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using System.Globalization;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O texto de cada causa da eliminação num curso. O número que aparece é o que o edital declara, nunca a nota da pessoa.</summary>
public static class TextosDaCausaDaEliminacao
{
    // Sem os zeros à direita com que o número foi gravado.
    private const string FormatoDoNumero = "0.############################";

    private static readonly CultureInfo Portugues = CultureInfo.GetCultureInfo("pt-BR");

    /// <param name="avaliacao">A avaliação da versão publicada que o cálculo usou.</param>
    /// <exception cref="ArgumentException">A avaliação não tem a regra, a área ou a etapa da causa.</exception>
    public static string De(CausaDaEliminacao causa, AvaliacaoDeclarada avaliacao)
    {
        ArgumentNullException.ThrowIfNull(causa);
        ArgumentNullException.ThrowIfNull(avaliacao);
        return causa switch
        {
            { Situacao: SituacaoDaEdicaoComparada.SemResultado } => "Sem resultado no INEP",
            { Situacao: SituacaoDaEdicaoComparada.Eliminada, PosicaoDaRegra: { } posicao } => DaRegra(CausaDaEliminacao.ParametrosDaRegra(posicao, avaliacao), avaliacao),
            _ => throw new ArgumentException("A causa não é de eliminação.", nameof(causa)),
        };
    }

    private static string DaRegra(ParametrosRegraEliminacao parametros, AvaliacaoDeclarada avaliacao) => parametros switch
    {
        ParametrosEliminacaoPorCorteEmAreaDoEnem corte => NotaAbaixoDe(corte.Minimo, Area(corte.AreaCodigo, avaliacao)),
        ParametrosEliminacaoPorZeroEmAreaDoEnem => "Nota zero em área do ENEM",
        ParametrosEliminacaoPorFaltaEmDiaDeProvaDoEnem => "Falta em dia de prova do ENEM",
        ParametrosEliminacaoPorNotaMinimaNaEtapa minima => NotaAbaixoDe(minima.NotaMinima, Etapa(minima.EtapaId, avaliacao)),
        ParametrosEliminacaoPorAusenciaNaEtapa ausencia => $"Ausência em {Etapa(ausencia.EtapaId, avaliacao)}",
        _ => throw new ArgumentOutOfRangeException(nameof(parametros), parametros.GetType().Name, "Regra de eliminação sem texto."),
    };

    private static string NotaAbaixoDe(decimal minimo, string lugar) => $"Nota abaixo de {minimo.ToString(FormatoDoNumero, Portugues)} em {lugar}";

    private static string Area(string codigo, AvaliacaoDeclarada avaliacao) =>
        avaliacao.Classificacao?.QuadroPesoAreaEnem.SelectMany(static grupo => grupo.Areas)
            .FirstOrDefault(area => string.Equals(area.Codigo, codigo, StringComparison.Ordinal))?.Rotulo
        ?? throw new ArgumentException($"A área {codigo} não está no quadro de pesos por área da avaliação informada.", nameof(codigo));

    private static string Etapa(Guid id, AvaliacaoDeclarada avaliacao) =>
        avaliacao.Etapas.FirstOrDefault(etapa => etapa.Id == id)?.Nome
        ?? throw new ArgumentException($"A etapa {id} não está na avaliação informada.", nameof(id));
}
