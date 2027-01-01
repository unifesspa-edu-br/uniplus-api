namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>De onde vem o resultado publicado de uma avaliação.</summary>
public enum OrigemDoResultadoDaAvaliacao
{
    /// <summary>A banca avaliou: o resultado é o do parecer.</summary>
    [CodigoDeContrato("PARECER", "Parecer da banca")]
    Parecer = 1,

    /// <summary>A pessoa não enviou os documentos até o fim do prazo, e por isso não houve o que avaliar.</summary>
    [CodigoDeContrato("SEM_ENVIO", "Não concluiu o envio dos documentos no prazo")]
    SemEnvio = 2,

    /// <summary>A pessoa faltou à sessão da banca.</summary>
    [CodigoDeContrato("FALTA", "Falta à sessão")]
    Falta = 3,
}
