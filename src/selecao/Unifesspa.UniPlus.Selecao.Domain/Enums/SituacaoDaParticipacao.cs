namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Se a pessoa candidata concorre na oferta de curso ou foi eliminada nela.</summary>
public enum SituacaoDaParticipacao
{
    /// <summary>Tem nota e posição. Por si só, não indica vaga.</summary>
    [CodigoDeContrato("CLASSIFICAVEL", "Classificável")]
    Classificavel = 1,

    /// <summary>Nenhuma edição do ENEM indicada é válida, e uma regra do edital a elimina.</summary>
    [CodigoDeContrato("ELIMINADA", "Eliminada")]
    Eliminada = 2,
}
