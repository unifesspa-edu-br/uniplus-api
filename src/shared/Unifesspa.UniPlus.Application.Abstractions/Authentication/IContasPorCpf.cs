namespace Unifesspa.UniPlus.Application.Abstractions.Authentication;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>Procura, no provedor de identidade, a conta de uma pessoa pelo CPF completo.</summary>
public interface IContasPorCpf
{
    /// <summary>
    /// Devolve a conta habilitada do CPF, ou <see langword="null"/> quando não há conta, a conta está desativada ou
    /// há mais de uma conta para o mesmo CPF.
    /// </summary>
    /// <exception cref="ContasIndisponiveisException">
    /// O provedor falhou, não respondeu a tempo ou respondeu fora do combinado.
    /// </exception>
    Task<ContaEncontrada?> ObterAsync(Cpf cpf, CancellationToken cancellationToken);
}
