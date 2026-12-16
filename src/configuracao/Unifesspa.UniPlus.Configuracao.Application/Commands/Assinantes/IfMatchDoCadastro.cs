namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>O que a requisição trouxe no cabeçalho <c>If-Match</c>.</summary>
public enum FormaDoIfMatch
{
    /// <summary>O cabeçalho não veio.</summary>
    Ausente = 0,

    /// <summary>Uma única versão ou revisão forte foi informada.</summary>
    Informada = 1,

    /// <summary>Veio, mas não é uma única versão ou revisão forte.</summary>
    Malformada = 2,
}

/// <summary>A forma e o número informados no cabeçalho <c>If-Match</c>.</summary>
public readonly record struct IfMatchDoCadastro(FormaDoIfMatch Forma, int? Numero)
{
    /// <summary>A recusa correspondente à forma do cabeçalho, quando houver.</summary>
    public DomainError? Recusa => Forma switch
    {
        FormaDoIfMatch.Ausente => RecusasDoCadastroDeAssinantes.PrecondicaoRequerida,
        FormaDoIfMatch.Malformada => RecusasDoCadastroDeAssinantes.PrecondicaoMalformada,
        _ => null,
    };
}
