namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum SugestaoDaHomologacao
{
    [CodigoDeContrato("DEFERIR", "Sugere deferir")] Deferir,
    [CodigoDeContrato("NAO_DEFERIR", "Não sugere deferir")] NaoDeferir,
}
