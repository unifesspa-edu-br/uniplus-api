namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Códigos de erro do resultado preliminar consolidado por chamada.</summary>
public static class ResultadoDaChamadaErrorCodes
{
    /// <summary>A fase, a chamada ou o produto não existe, ou quem pede não tem acesso: a resposta é a mesma.</summary>
    public const string NaoEncontrado = "ResultadoDaChamada.NaoEncontrado";

    /// <summary>O resultado da chamada já foi publicado, e pedir a lista de novo não corrige o ato.</summary>
    public const string CorrecaoNaoDisponivel = "ResultadoDaChamada.CorrecaoNaoDisponivel";

    public const string EnvioEmAberto = "ResultadoDaChamada.EnvioEmAberto";

    /// <summary>Há convocados sem banca no resultado ou que ainda não foram a todas as que devem avaliá-los.</summary>
    public const string EncaminhamentoPendente = "ResultadoDaChamada.EncaminhamentoPendente";

    /// <summary>Há avaliações nas bancas sem parecer que valha.</summary>
    public const string AvaliacaoPendente = "ResultadoDaChamada.AvaliacaoPendente";
}
