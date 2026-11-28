namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Um dado que a regra de um formulário cita e o lugar da citação dentro da regra, com o nome que o documento da configuração
/// dá ao campo (<c>obrigatoriedade.quando[0][1].codigoDoDado</c>): cada ocorrência do dado é uma citação.
/// </summary>
public sealed record CitacaoDaRegra(string Fato, string Posicao)
{
    /// <summary>As condições do predicado, pela alternativa e pela posição na alternativa, sob o campo <paramref name="prefixo"/>.</summary>
    public static IEnumerable<CitacaoDaRegra> DoPredicado(PredicadoDnf? predicado, string prefixo) =>
        (predicado?.Clausulas ?? []).SelectMany((clausula, alternativa) => clausula.Condicoes
            .Select((condicao, posicao) => new CitacaoDaRegra(condicao.Fato, $"{prefixo}[{alternativa}][{posicao}].codigoDoDado")));

    /// <summary>Os dados que as restrições de valor citam, pela posição da restrição.</summary>
    public static IEnumerable<CitacaoDaRegra> DasRestricoes(IReadOnlyList<RestricaoValor> restricoes)
    {
        ArgumentNullException.ThrowIfNull(restricoes);

        return restricoes.SelectMany(DaRestricao);
    }

    private static IEnumerable<CitacaoDaRegra> DaRestricao(RestricaoValor restricao, int posicao) => restricao switch
    {
        OpcoesPermitidas permitidas => permitidas.Entradas
            .SelectMany((entrada, indice) => DoPredicado(entrada.Quando, $"restricoes[{posicao}].entradas[{indice}].quando")),
        OpcoesDasRespostas or MunicipiosDaUf => restricao.FatosCitados.Select(fato => new CitacaoDaRegra(fato, $"restricoes[{posicao}].codigosDosDados")),
        _ => [],
    };
}
