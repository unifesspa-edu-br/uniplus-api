namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>A revisão do cadastro de uma banca ou dos parâmetros da entrevista, que diz se a unidade viu o que vale agora antes de mudar.</summary>
/// <param name="Numero">O número da revisão; zero enquanto não há registro.</param>
public sealed record RevisaoDoRegistro(long Numero)
{
    /// <summary>A revisão do que a unidade ainda não registrou.</summary>
    public static RevisaoDoRegistro SemRegistro { get; } = new(0);

    /// <summary>O selo que a consulta devolve e a mudança seguinte repete.</summary>
    public string ETag => $"\"{Numero.ToString(CultureInfo.InvariantCulture)}\"";

    /// <summary>Confere se esta ainda é a revisão que a unidade leu antes de mudar.</summary>
    /// <returns>
    /// Falha quando a unidade não disse que revisão leu, ou aceita qualquer uma, e quando a revisão que ela leu já não é esta.
    /// </returns>
    public Result Conferir(PrecondicaoIfMatch lida) =>
        Conferir(lida, CadastroDaBancaErrors.RevisaoNaoInformada(), CadastroDaBancaErrors.Desatualizado());

    /// <summary>A mesma conferência, com as recusas de quem guarda o registro.</summary>
    public Result Conferir(PrecondicaoIfMatch lida, DomainError naoInformada, DomainError desatualizada)
    {
        ArgumentNullException.ThrowIfNull(lida);
        if (lida is not { Presente: true, EhCuringa: false })
        {
            return Result.Failure(naoInformada);
        }

        return lida.Casa(ETag) ? Result.Success() : Result.Failure(desatualizada);
    }
}
