namespace Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Um motivo do resultado de quem não concluiu o envio.</summary>
public sealed record MotivoDeQuemNaoEnviou(string Codigo, string Descricao, Guid MotivoDeDecisaoOrigemId);

/// <summary>
/// O que o resultado diz de quem não concluiu o envio dos documentos no prazo: a falta é o resultado desfavorável da análise
/// documental, e só dela, com os motivos que o edital cadastrou para isso. Sem motivo cadastrado, a lista vem vazia.
/// </summary>
public static class ResultadoDeQuemNaoEnviou
{
    public const TipoMotivoDeDecisao TipoDeDecisao = TipoMotivoDeDecisao.AnaliseDocumental;

    public static IReadOnlyList<MotivoDeQuemNaoEnviou> Motivos(
        IEnumerable<MotivoDeDecisaoDoProcesso> daVersao, IReadOnlyCollection<LugarDaDecisao> lugaresDaAnalise)
    {
        ArgumentNullException.ThrowIfNull(daVersao);
        ArgumentNullException.ThrowIfNull(lugaresDaAnalise);
        string semEnvio = SubclassificacaoDaAnaliseDocumental.SemEnvio.Codigo();
        return
        [
            .. daVersao
                .Where(motivo => motivo.Tipo == TipoDeDecisao && motivo.Subclassificacao == semEnvio && lugaresDaAnalise.Contains(motivo.Lugar))
                .Select(static motivo => new MotivoDeQuemNaoEnviou(motivo.Codigo.Valor, motivo.Descricao, motivo.MotivoDeDecisaoOrigemId))
                .Distinct()
                .OrderBy(static motivo => motivo.Codigo, StringComparer.Ordinal),
        ];
    }
}
