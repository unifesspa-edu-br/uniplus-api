namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Collections.Frozen;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O enquadramento de cada condição da regra para uma inscrição, por alternativa e condição, e os dados calculados que ela ainda não gravou.</summary>
internal sealed record EnquadramentoDaInscricao(IReadOnlyList<IReadOnlyList<Ternario>> PorCondicao, IReadOnlyList<DadoCalculadoAGravar> CalculadosAGravar)
{
    /// <summary>A regra sem enquadramento: toda condição se aplica a toda inscrição.</summary>
    internal static EnquadramentoDaInscricao TodasSeAplicam(RegraDeHomologacaoDasInscricoes regra) =>
        new(EnquadramentoNaVersaoFixada.PorCondicao(regra, static _ => Ternario.Verdadeiro), []);
}

/// <summary>
/// Avalia o enquadramento das condições da regra de homologação sobre a inscrição enviada, na versão do formulário que ela
/// fixou e com as opções de curso dela (UNI-REQ-0265). A condição sem enquadramento se aplica a toda inscrição.
/// </summary>
internal sealed class EnquadramentoNaVersaoFixada(ContextoDaVersaoFixada contexto, RegraDeHomologacaoDasInscricoes regra)
    : IAvaliacaoNaVersaoFixada<EnquadramentoDaInscricao>
{
    private readonly DadosDasCondicoesNaVersaoFixada _dados = new(contexto, Enquadramentos(regra));

    public bool CalculaDadoDeData => _dados.CalculaDadoDeData;

    public RespostasPedidas Pedidas => _dados.Pedidas;

    internal static string[] DadosCitados(RegraDeHomologacaoDasInscricoes regra) =>
        DadosDasCondicoesNaVersaoFixada.DadosCitados(Enquadramentos(regra));

    internal static IReadOnlyList<IReadOnlyList<Ternario>> PorCondicao(RegraDeHomologacaoDasInscricoes regra, Func<CondicaoDeHomologacao, Ternario> avaliar) =>
        [.. regra.Alternativas.Select(alternativa => (IReadOnlyList<Ternario>)[.. alternativa.Condicoes.Select(avaliar)])];

    public EnquadramentoDaInscricao Avaliar(RespostasLidasParaOEnquadramento lida, EnvioDasRespostas? envio, IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas)
    {
        DadosResolvidosDaInscricao resolvidos = _dados.Resolver(lida, envio, datas, FrozenDictionary<string, DadoResolvido>.Empty);
        return new(PorCondicao(regra, condicao => condicao.Enquadramento?.Avaliar(resolvidos.Dados) ?? Ternario.Verdadeiro), resolvidos.CalculadosAGravar);
    }

    private static IEnumerable<PredicadoDnf> Enquadramentos(RegraDeHomologacaoDasInscricoes regra) =>
        regra.Alternativas.SelectMany(static alternativa => alternativa.Condicoes).Select(static condicao => condicao.Enquadramento).OfType<PredicadoDnf>();
}
