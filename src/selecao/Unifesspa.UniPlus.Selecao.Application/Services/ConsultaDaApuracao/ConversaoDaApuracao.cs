namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

internal static class ConversaoDaApuracao
{
    internal static ApuracaoDaInscricaoDto Converter(LinhaApurada linha) =>
        new(linha.InscricaoId, linha.NumeroDaInscricao,
            linha.Proposta is { } proposta ? CodigoComRotulo<SugestaoDaApuracao>.De(Sugestao(proposta.Sugestao)) : null,
            linha.Proposta is { } apurada ? [.. apurada.Alternativas.Select(Alternativa)] : null,
            linha.Causa is { } causa ? CodigoComRotulo<CausaDaRecusaDaApuracao>.De(causa) : null,
            linha.Parecer is { } parecer ? new(CodigoComRotulo<ResultadoDaDecisaoDaHomologacao>.De(parecer.Resultado), parecer.MotivoId, parecer.DecididoEm) : null);

    private static AlternativaDaApuracaoDto Alternativa(IReadOnlyList<AvaliacaoDaCondicao> condicoes, int posicao) =>
        new(posicao + 1, [.. condicoes.Select(Condicao)]);

    private static CondicaoDaApuracaoDto Condicao(AvaliacaoDaCondicao avaliacao, int posicao) =>
        new(posicao + 1, avaliacao.Condicao.Tipo.Codigo(), avaliacao.Condicao.EdicaoDoExame,
            CodigoComRotulo<SituacaoDaApuracao>.De(Situacao(avaliacao.Situacao)), Evidencia(avaliacao.Evidencia));

    private static EvidenciaDaCondicaoDto Evidencia(EvidenciaDoRetornoDoInep evidencia) =>
        new(CodigoComRotulo<FormaDaEvidenciaDaApuracao>.De(Forma(evidencia.Forma)), evidencia.PartesRecebidas, evidencia.TotalDePartes);

    private static SugestaoDaApuracao Sugestao(SugestaoDaHomologacao valor) => valor switch
    {
        SugestaoDaHomologacao.Deferir => SugestaoDaApuracao.Deferir,
        SugestaoDaHomologacao.NaoDeferir => SugestaoDaApuracao.NaoDeferir,
        _ => throw new ArgumentOutOfRangeException(nameof(valor)),
    };

    private static SituacaoDaApuracao Situacao(SituacaoDaCondicao valor) => valor switch
    {
        SituacaoDaCondicao.Cumprida => SituacaoDaApuracao.Cumprida,
        SituacaoDaCondicao.NaoCumprida => SituacaoDaApuracao.NaoCumprida,
        SituacaoDaCondicao.EmApuracao => SituacaoDaApuracao.EmApuracao,
        _ => throw new ArgumentOutOfRangeException(nameof(valor)),
    };

    private static FormaDaEvidenciaDaApuracao Forma(FormaDaEvidenciaDoInep valor) => valor switch
    {
        FormaDaEvidenciaDoInep.EdicaoNaoIndicada => FormaDaEvidenciaDaApuracao.EdicaoNaoIndicada,
        FormaDaEvidenciaDoInep.InscricoesAindaAbertas => FormaDaEvidenciaDaApuracao.InscricoesAindaAbertas,
        FormaDaEvidenciaDoInep.InscricaoForaDoUltimoEnvio => FormaDaEvidenciaDaApuracao.InscricaoForaDoUltimoEnvio,
        FormaDaEvidenciaDoInep.ConsultaIncompleta => FormaDaEvidenciaDaApuracao.ConsultaIncompleta,
        FormaDaEvidenciaDoInep.ConsultaAindaNaoGerada => FormaDaEvidenciaDaApuracao.ConsultaAindaNaoGerada,
        FormaDaEvidenciaDoInep.ConflitoPendente => FormaDaEvidenciaDaApuracao.ConflitoPendente,
        FormaDaEvidenciaDoInep.ComResultado => FormaDaEvidenciaDaApuracao.ComResultado,
        FormaDaEvidenciaDoInep.SemResultado => FormaDaEvidenciaDaApuracao.SemResultado,
        _ => throw new ArgumentOutOfRangeException(nameof(valor)),
    };
}
