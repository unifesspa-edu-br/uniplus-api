namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Se a pessoa convocada compareceu à sessão da banca.</summary>
public enum SituacaoDaPresenca
{
    [CodigoDeContrato("PRESENTE", "Presente", Descricao = "A pessoa compareceu à sessão.")]
    Presente = 1,

    [CodigoDeContrato("FALTA", "Falta", Descricao = "A pessoa não compareceu à sessão.")]
    Falta = 2,
}
