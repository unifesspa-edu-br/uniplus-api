namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Recusas da definição de como as pessoas de uma análise são distribuídas entre as bancas.</summary>
public static class FormaDeEncaminhamentoErrorCodes
{
    /// <summary>A unidade não disse que revisão leu.</summary>
    public const string RevisaoNaoInformada = "FormaDeEncaminhamento.RevisaoNaoInformada";

    /// <summary>A análise não recebe pessoas convocadas em chamada.</summary>
    public const string NaoSeAplica = "FormaDeEncaminhamento.NaoSeAplica";

    /// <summary>A forma não foi informada ou não existe.</summary>
    public const string Invalida = "FormaDeEncaminhamento.Invalida";

    /// <summary>A forma mudou depois que a unidade a leu.</summary>
    public const string Desatualizada = "FormaDeEncaminhamento.Desatualizada";
}
