namespace Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;

/// <summary>A regra que diz se um e-mail é institucional.</summary>
public static class EmailInstitucional
{
    /// <summary>O domínio do e-mail, o que vem depois do último «@», é um dos institucionais.</summary>
    public static bool Pertence(string email, IDominiosInstitucionais dominios)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentNullException.ThrowIfNull(dominios);

        int arroba = email.LastIndexOf('@');

        return arroba > 0 && email.IndexOf('@', StringComparison.Ordinal) == arroba && dominios.Contem(email[(arroba + 1)..]);
    }
}
