namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

/// <summary>
/// Os motivos que a pré-análise oferece para pedir reenvio e para o parecer preliminar: os desfavoráveis da análise documental que a
/// pré-análise antecede (UNI-REQ-0642).
/// </summary>
/// <remarks>
/// A etapa de pré-análise não decide e não tem motivos próprios. Os da heteroidentificação e os da avaliação biopsicossocial, ligadas
/// à mesma pré-análise, ficam de fora: julgam o mérito, e um pedido de reenvio só diz o que corrigir na documentação.
/// O da falta de envio dos documentos também: quem o aplica é o sistema.
/// </remarks>
public static class MotivosDaPreAnalise
{
    /// <param name="daVersao">Os motivos da versão do edital fixada pela convocação.</param>
    /// <param name="chaveDaPreAnalise">A chave da etapa de pré-análise, que a análise documental declara como anterior a ela.</param>
    public static IReadOnlyList<MotivoDeDecisaoDoProcesso> Oferecidos(IEnumerable<MotivoDeDecisaoDoProcesso> daVersao,
        string chaveDaPreAnalise, IEnumerable<EtapaProcesso> etapas, IEnumerable<FaseCronograma> fases)
    {
        ArgumentNullException.ThrowIfNull(daVersao);
        ArgumentException.ThrowIfNullOrEmpty(chaveDaPreAnalise);
        ArgumentNullException.ThrowIfNull(etapas);
        ArgumentNullException.ThrowIfNull(fases);
        HashSet<LugarDaDecisao> analises = AnalisesLigadas(chaveDaPreAnalise, etapas, fases);
        return [.. daVersao.Where(motivo => analises.Contains(motivo.Lugar) && DesfavoravelDaAnaliseDocumental(motivo))
            .OrderBy(static motivo => motivo.Codigo.Valor, StringComparer.Ordinal)
            .DistinctBy(static motivo => motivo.MotivoDeDecisaoOrigemId)];
    }

    private static HashSet<LugarDaDecisao> AnalisesLigadas(
        string chaveDaPreAnalise, IEnumerable<EtapaProcesso> etapas, IEnumerable<FaseCronograma> fases) =>
    [
        .. etapas.Where(etapa => string.Equals(etapa.EtapaDePreAnaliseChave, chaveDaPreAnalise, StringComparison.Ordinal))
            .Select(static etapa => LugarDaDecisao.DaEtapa(etapa.Id)),
        .. fases.Where(fase => string.Equals(fase.EtapaDePreAnaliseChave, chaveDaPreAnalise, StringComparison.Ordinal))
            .Select(static fase => LugarDaDecisao.DaFase(fase.TipoFaseOrigemId)),
    ];

    private static bool DesfavoravelDaAnaliseDocumental(MotivoDeDecisaoDoProcesso motivo) =>
        motivo is { Tipo: TipoMotivoDeDecisao.AnaliseDocumental, Sentido: SentidoDoMotivo.Desfavoravel, EhDaFaltaDeEnvio: false };
}
