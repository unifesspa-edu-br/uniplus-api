namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;

internal static class ConversaoDaApuracao
{
    internal static ApuracaoDaInscricaoDto Converter(LinhaApurada linha) =>
        new(linha.InscricaoId, linha.NumeroDaInscricao,
            linha.Proposta is { } proposta ? CodigoComRotulo<SugestaoDaHomologacao>.De(proposta.Sugestao) : null,
            linha.Proposta is { } apurada ? [.. apurada.Alternativas.Select(Alternativa)] : null,
            linha.Causa is { } causa ? CodigoComRotulo<CausaDaRecusaDaApuracao>.De(causa) : null,
            linha.Parecer is { } parecer ? new(CodigoComRotulo<ResultadoDaDecisaoDaHomologacao>.De(parecer.Resultado), parecer.MotivoId, parecer.DecididoEm) : null);

    private static AlternativaDaApuracaoDto Alternativa(IReadOnlyList<AvaliacaoDaCondicao> condicoes, int posicao) =>
        new(posicao + 1, [.. condicoes.Select(Condicao)]);

    private static CondicaoDaApuracaoDto Condicao(AvaliacaoDaCondicao avaliacao, int posicao) =>
        new(posicao + 1, avaliacao.Condicao.Tipo.Codigo(), avaliacao.Condicao.EdicaoDoExame,
            CodigoComRotulo<SituacaoDaCondicao>.De(avaliacao.Situacao), Evidencia(avaliacao.Evidencia));

    private static EvidenciaDaCondicaoDto Evidencia(EvidenciaDoRetornoDoInep evidencia) =>
        new(CodigoComRotulo<FormaDaEvidenciaDoInep>.De(evidencia.Forma), evidencia.PartesRecebidas, evidencia.TotalDePartes);

}
