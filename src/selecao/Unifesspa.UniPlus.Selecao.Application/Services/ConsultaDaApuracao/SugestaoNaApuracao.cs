namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum SugestaoNaApuracao
{
    [CodigoDeContrato("DEFERIR", "Sugere deferir")]
    Deferir,
    [CodigoDeContrato("NAO_DEFERIR", "Não sugere deferir")]
    NaoDeferir,
    [CodigoDeContrato("SEM_SUGESTAO", "Sem sugestão")]
    SemSugestao,
}
