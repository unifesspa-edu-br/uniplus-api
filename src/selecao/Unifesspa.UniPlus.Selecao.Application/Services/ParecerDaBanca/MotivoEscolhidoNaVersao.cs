namespace Unifesspa.UniPlus.Selecao.Application.Services.ParecerDaBanca;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

/// <summary>
/// O motivo que a versão do edital escolheu para o tipo de decisão e o lugar. O mesmo motivo pode estar em vários lugares, cada um
/// com a sua descrição.
/// </summary>
internal static class MotivoEscolhidoNaVersao
{
    internal static MotivoDeDecisaoDoProcesso? Escolhido(
        this IEnumerable<MotivoDeDecisaoDoProcesso> daVersao, Guid motivoId, TipoMotivoDeDecisao tipo, LugarDaDecisao lugar) =>
        daVersao.FirstOrDefault(motivo => motivo.MotivoDeDecisaoOrigemId == motivoId && motivo.Tipo == tipo && motivo.Lugar == lugar);
}
