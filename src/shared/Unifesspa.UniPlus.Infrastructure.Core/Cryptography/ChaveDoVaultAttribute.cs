namespace Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

/// <summary>
/// Marca a constante de texto que nomeia uma chave do Vault. A verificação de saúde reúne as constantes marcadas em todos
/// os projetos do Uni+ que o executável alcança; a chave sem a marca não é verificada.
/// </summary>
/// <param name="uso">Operação para a qual a chave é usada, que a verificação executa.</param>
[AttributeUsage(AttributeTargets.Field)]
public sealed class ChaveDoVaultAttribute(UsoDaChaveDoVault uso) : Attribute
{
    public UsoDaChaveDoVault Uso { get; } = uso;
}
