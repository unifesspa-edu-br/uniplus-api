namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum ResultadoDoReenvioDaDecisao
{
    [CodigoDeContrato("APLICADA", "Decisão aplicada")]
    Aplicada = 1,
    [CodigoDeContrato("JA_APLICADA", "Decisão já estava aplicada")]
    JaAplicada = 2,
    [CodigoDeContrato("IMPEDIDA", "Decisão não aplicada: há impedimento")]
    Impedida = 3,
    [CodigoDeContrato("FALHOU", "Decisão não aplicada por problema técnico")]
    Falhou = 4,
}
