namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>A recusa de quem perdeu a disputa pelo mesmo dado com outra operação simultânea (ADR-0119).</summary>
public static class ConcorrenciaErrorCodes
{
    public const string Conflito = "uniplus.concorrencia.conflito";
}
