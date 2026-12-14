namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum TitularidadeNaBanca
{
    [CodigoDeContrato("TITULAR", "Titular", Descricao = "Titular")]
    Titular = 1,
    [CodigoDeContrato("SUPLENTE", "Suplente", Descricao = "Suplente")]
    Suplente,
}
