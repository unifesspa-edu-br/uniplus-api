namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;

/// <summary>Uma inscrição com as notas do ENEM.</summary>
/// <param name="EdicoesPorOferta">
/// Em cada oferta de curso escolhida, as edições do ENEM indicadas: a média é a dos pesos do curso, por isso muda de uma oferta para outra.
/// </param>
public sealed record PessoaNoCalculo(
    DadosDaInscricaoNoCalculo Dados,
    IReadOnlyDictionary<Guid, IReadOnlyList<EdicaoDoEnemNaOferta>> EdicoesPorOferta);
