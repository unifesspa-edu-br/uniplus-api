namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum SituacaoDaCondicao
{
    [CodigoDeContrato("CUMPRIDA", "Cumprida")] Cumprida,
    [CodigoDeContrato("NAO_CUMPRIDA", "Não cumprida")] NaoCumprida,
    [CodigoDeContrato("EM_APURACAO", "Em apuração")] EmApuracao,
}
