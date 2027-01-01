namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>De onde vem o resultado contestado que a banca do recurso lê.</summary>
public enum SituacaoDoResultadoContestado
{
    /// <summary>O ato publicou o resultado avaliado pela banca.</summary>
    [CodigoDeContrato("PARECER", "Parecer da banca")]
    Parecer = 1,

    /// <summary>A pessoa não enviou os documentos até o fim do prazo, e por isso não houve o que avaliar.</summary>
    [CodigoDeContrato("SEM_ENVIO", "Não concluiu o envio dos documentos no prazo")]
    SemEnvio = 2,

    /// <summary>O ato não publicou cálculo da classificação, ou o cálculo publicado não traz a inscrição.</summary>
    [CodigoDeContrato("SEM_CALCULO", "Sem cálculo da classificação para a inscrição")]
    SemCalculo = 3,

    /// <summary>No recurso contra a classificação, o cálculo publicado traz a inscrição, e não há parecer que valha para ela.</summary>
    [CodigoDeContrato("SEM_PARECER", "Cálculo publicado sem parecer da banca")]
    SemParecer = 4,

    /// <summary>O ato publicou a falta à sessão.</summary>
    [CodigoDeContrato("FALTA", "Falta à sessão")]
    Falta = 5,
}
