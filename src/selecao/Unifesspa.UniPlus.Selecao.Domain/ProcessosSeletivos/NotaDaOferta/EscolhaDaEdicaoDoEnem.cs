namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Escolhe, em cada oferta de curso, a edição do ENEM mais vantajosa para a pessoa candidata entre as que nenhuma regra de eliminação do
/// processo atinge.
/// </summary>
public static class EscolhaDaEdicaoDoEnem
{
    /// <param name="edicoes">As edições indicadas na inscrição, uma por ano, em qualquer ordem.</param>
    /// <param name="acrescimo">O Fator do processo, para quem tem direito a ele; nulo nos demais casos.</param>
    public static ResultadoDaEscolhaDaEdicao Escolher(
        RegrasDaEscolhaDaEdicao regras, IReadOnlyList<EdicaoDoEnemNaOferta> edicoes, ConfiguracaoDoFada? acrescimo)
    {
        ArgumentNullException.ThrowIfNull(regras);
        ArgumentNullException.ThrowIfNull(edicoes);
        if (edicoes.Count == 0)
            throw new ArgumentException("Informe ao menos uma edição do ENEM.", nameof(edicoes));
        if (edicoes.DistinctBy(static edicao => edicao.Edicao.Ano).Count() != edicoes.Count)
            throw new ArgumentException("Cada edição do ENEM entra uma só vez na comparação.", nameof(edicoes));
        if (acrescimo is not null && !ReferenceEquals(acrescimo, regras.Fada))
            throw new ArgumentException("O acréscimo não é o do Fator que o processo declara.", nameof(acrescimo));
        EdicaoDoEnemComparada[] comparadas =
            [.. edicoes.OrderBy(static edicao => edicao.Edicao.Ano).Select(edicao => Comparar(regras, edicao, acrescimo))];
        return new(comparadas, MaisVantajosa(regras, [.. comparadas.Where(static comparada => comparada.Valida)]));
    }

    private static EdicaoDoEnemComparada Comparar(RegrasDaEscolhaDaEdicao regras, EdicaoDoEnemNaOferta edicao, ConfiguracaoDoFada? acrescimo) =>
        new(edicao,
            edicao.Media is { } media ? ValorComparado(regras, media, acrescimo) : null,
            ApuracaoDasEliminacoes.Apurar(regras.Eliminacoes, new(edicao.Areas, edicao.Retorno, ResultadosDaEtapa(regras, edicao))));

    // Único lugar que define com que valor as edições são comparadas.
    private static decimal ValorComparado(RegrasDaEscolhaDaEdicao regras, MediaPonderada media, ConfiguracaoDoFada? acrescimo) =>
        CalculoDaNotaFinal.Calcular(media, regras.Precisao, acrescimo).Valor;

    // Sem o Fator, a nota da etapa é a média cortada; com ele, a regra de nota mínima desta etapa não tem cálculo.
    private static IReadOnlyList<ResultadoNaEtapa> ResultadosDaEtapa(RegrasDaEscolhaDaEdicao regras, EdicaoDoEnemNaOferta edicao) =>
        edicao.Media is { } media ? [new ResultadoNaEtapa(regras.EtapaId, regras.Precisao.Cortar(media), Faltou: false)] : [];

    private static EdicaoDoEnemUsada? MaisVantajosa(RegrasDaEscolhaDaEdicao regras, IReadOnlyList<EdicaoDoEnemComparada> validas)
    {
        if (validas.Count == 0)
            return null;
        ResultadoDaEscolhaDaNota escolha = EscolhaDaNotaMaisVantajosa.Escolher(
            [.. validas.Select(EmComparacao)], regras.AreasDeDesempateEmOrdem);
        // As edições estão em ordem de ano: entre as que continuam empatadas, a última é a mais recente.
        return new(validas[escolha.Restantes[^1]], MotivoDe(escolha.Decisao), escolha.AreaQueDecidiu);
    }

    private static NotaEmComparacao EmComparacao(EdicaoDoEnemComparada comparada) =>
        new(comparada.ValorComparado!.Value,
            comparada.Edicao.Areas.ToDictionary(static area => area.AreaCodigo, static area => area.Nota, StringComparer.Ordinal));

    private static MotivoDaEscolhaDaEdicao MotivoDe(MotivoDaIndicacaoDaNota decisao) => decisao switch
    {
        MotivoDaIndicacaoDaNota.SoUmaNota => MotivoDaEscolhaDaEdicao.SoUmaEdicaoValida,
        MotivoDaIndicacaoDaNota.MaiorNota => MotivoDaEscolhaDaEdicao.MaiorNota,
        MotivoDaIndicacaoDaNota.DesempatePorArea => MotivoDaEscolhaDaEdicao.DesempatePorArea,
        MotivoDaIndicacaoDaNota.Empate => MotivoDaEscolhaDaEdicao.EdicaoMaisRecente,
        _ => throw new InvalidOperationException("A escolha da nota devolveu um motivo que não se aplica às edições do ENEM."),
    };
}
