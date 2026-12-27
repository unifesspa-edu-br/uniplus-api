namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>O resultado da decisão do recurso.</summary>
public enum ResultadoDoRecurso
{
    [CodigoDeContrato("DEFERIDO", "Deferido")]
    Deferido = 1,

    [CodigoDeContrato("INDEFERIDO", "Indeferido")]
    Indeferido = 2,
}
