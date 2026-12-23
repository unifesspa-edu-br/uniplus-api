namespace Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

using System.Reflection;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Reúne as chaves do Vault que os projetos do Uni+ declaram com <see cref="ChaveDoVaultAttribute"/>.</summary>
internal static class ChavesDoVaultDeclaradas
{
    private const BindingFlags ConstantesDoTipo =
        BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    /// <summary>
    /// As chaves declaradas no executável e nos projetos do Uni+ que ele alcança, inclusive em membro não público. O mesmo
    /// nome com o mesmo uso aparece uma vez.
    /// </summary>
    /// <exception cref="InvalidOperationException">A marca está num campo que não é constante.</exception>
    public static IReadOnlyList<ChaveDoVault> AlcancadasAPartirDe(Assembly executavel) =>
    [
        .. AssembliesDoUniPlus.AlcancadosAPartirDe(executavel)
            .SelectMany(static assembly => assembly.GetTypes())
            .SelectMany(static tipo => tipo.GetFields(ConstantesDoTipo))
            .SelectMany(static campo => campo.GetCustomAttributes<ChaveDoVaultAttribute>()
                .Select(marca => new ChaveDoVault((string)campo.GetRawConstantValue()!, marca.Uso)))
            .Distinct(),
    ];
}
