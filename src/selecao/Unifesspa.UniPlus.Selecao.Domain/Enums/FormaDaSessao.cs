namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Forma declarada para a sessão da banca.</summary>
public enum FormaDaSessao
{
    /// <summary>Sessão em local físico.</summary>
    [CodigoDeContrato("PRESENCIAL", "Presencial")]
    Presencial = 1,

    /// <summary>Sessão por videoconferência.</summary>
    [CodigoDeContrato("VIDEOCONFERENCIA", "Videoconferência")]
    Videoconferencia = 2,
}
