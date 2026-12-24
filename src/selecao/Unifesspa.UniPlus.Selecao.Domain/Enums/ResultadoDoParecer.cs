namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>O resultado do parecer sobre o cadastro, decorrente das decisões sobre os documentos.</summary>
public enum ResultadoDoParecer
{
    [CodigoDeContrato("DEFERIDA", "Deferida")]
    Deferida = 1,

    [CodigoDeContrato("INDEFERIDA", "Indeferida")]
    Indeferida = 2,
}
