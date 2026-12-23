namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Diz se dar razão ao recurso já melhora o resultado, sem depender de correção de nota. É o caso das matérias que decidem a
/// situação da pessoa, como a isenção da taxa e a análise dos documentos.
/// </summary>
internal static class MelhoraPelaSituacao
{
    /// <exception cref="ArgumentOutOfRangeException">O tipo de decisão não tem resposta declarada.</exception>
    internal static bool Basta(TipoMotivoDeDecisao tipo) => tipo switch
    {
        TipoMotivoDeDecisao.IsencaoDaTaxa or TipoMotivoDeDecisao.HomologacaoDasInscricoes or TipoMotivoDeDecisao.AnaliseDocumental => true,
        TipoMotivoDeDecisao.Heteroidentificacao or TipoMotivoDeDecisao.AvaliacaoBiopsicossocial => true,
        TipoMotivoDeDecisao.Classificacao or TipoMotivoDeDecisao.GabaritoDaProva or TipoMotivoDeDecisao.NotaDaEtapa => false,
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Não está declarado se este tipo de decisão melhora sem correção."),
    };
}
