namespace Unifesspa.UniPlus.Selecao.Application.Services.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>Só a conta com e-mail institucional recebe perfil e, por isso, entra em portaria.</summary>
internal static class EmailDaConta
{
    internal static bool EhInstitucional(ContaEncontrada conta, IDominiosInstitucionais dominios) =>
        !string.IsNullOrWhiteSpace(conta.Email) && EmailInstitucional.Pertence(conta.Email, dominios);
}
