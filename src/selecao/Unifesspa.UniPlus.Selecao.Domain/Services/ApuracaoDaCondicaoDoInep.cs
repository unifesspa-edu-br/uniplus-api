namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;

public sealed record AvaliacaoDaCondicao(CondicaoDeHomologacao Condicao, SituacaoDaCondicao Situacao, EvidenciaDoRetornoDoInep Evidencia);

public static class ApuracaoDaCondicaoDoInep
{
    public static AvaliacaoDaCondicao Avaliar(CondicaoDeHomologacao condicao, Ternario enquadramento, EvidenciaDoRetornoDoInep evidencia)
    {
        ArgumentNullException.ThrowIfNull(condicao);
        ArgumentNullException.ThrowIfNull(evidencia);
        if (condicao.Tipo != TipoDeCondicaoDeHomologacao.ResultadoNoRetornoDoInep)
        {
            throw new InvalidOperationException("A condição não é de resultado no retorno do INEP.");
        }
        if (condicao.EdicaoDoExame != evidencia.EdicaoDoExame)
        {
            throw new ArgumentException("A edição da evidência difere da edição da condição.", nameof(evidencia));
        }
        return new(condicao, SituacaoDoEnquadramento(enquadramento, evidencia.Forma), evidencia);
    }

    private static SituacaoDaCondicao SituacaoDoEnquadramento(Ternario enquadramento, FormaDaEvidenciaDoInep forma) => enquadramento switch
    {
        Ternario.Falso => SituacaoDaCondicao.Cumprida,
        Ternario.Indeterminado => SituacaoDaCondicao.EmApuracao,
        Ternario.Verdadeiro => SituacaoDaEvidencia(forma),
        _ => throw new ArgumentOutOfRangeException(nameof(enquadramento)),
    };

    private static SituacaoDaCondicao SituacaoDaEvidencia(FormaDaEvidenciaDoInep forma) => forma switch
    {
        FormaDaEvidenciaDoInep.EdicaoNaoIndicada or FormaDaEvidenciaDoInep.SemResultado => SituacaoDaCondicao.NaoCumprida,
        FormaDaEvidenciaDoInep.ComResultado => SituacaoDaCondicao.Cumprida,
        FormaDaEvidenciaDoInep.InscricoesAindaAbertas or FormaDaEvidenciaDoInep.InscricaoForaDoUltimoEnvio
            or FormaDaEvidenciaDoInep.ConsultaIncompleta or FormaDaEvidenciaDoInep.ConsultaAindaNaoGerada or FormaDaEvidenciaDoInep.ConflitoPendente => SituacaoDaCondicao.EmApuracao,
        _ => throw new ArgumentOutOfRangeException(nameof(forma)),
    };
}
