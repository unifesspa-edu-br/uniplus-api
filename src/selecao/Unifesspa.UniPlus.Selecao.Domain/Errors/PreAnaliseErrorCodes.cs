namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Códigos de erro próprios da banca que confere os documentos e pede o reenvio, sem decidir.</summary>
public static class PreAnaliseErrorCodes
{
    /// <summary>Terminou o prazo do formulário em que os documentos foram pedidos.</summary>
    public const string PrazoEncerrado = "PreAnalise.PrazoEncerrado";

    public const string JaConcluida = "PreAnalise.JaConcluida";
    public const string NaoConcluida = "PreAnalise.NaoConcluida";
    public const string SemReenvioParaRever = "PreAnalise.SemReenvioParaRever";
    public const string MotivoNaoInformado = "PreAnalise.MotivoNaoInformado";

    public const string MotivoNaoSeAplica = "PreAnalise.MotivoNaoSeAplica";

    /// <summary>Quem concluiu a pré-análise não está mais em exercício na banca dela com a designação que tinha, e ela não pode ser devolvida.</summary>
    public const string QuemConcluiuForaDeExercicio = "PreAnalise.QuemConcluiuForaDeExercicio";
}
