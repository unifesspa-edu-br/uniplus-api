namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>CPFs montados de números em sequência, para o teste que precisa de muitas pessoas diferentes.</summary>
internal static class CpfsFicticios
{
    internal static Cpf[] Sequencia(int quantos) => [.. Enumerable.Range(1, quantos).Select(Numero)];

    private static Cpf Numero(int numero)
    {
        string nove = numero.ToString("D9", CultureInfo.InvariantCulture);
        string dez = nove + Verificador(nove);
        return Cpf.Criar(dez + Verificador(dez)).Value!;
    }

    private static int Verificador(string digitos)
    {
        int resto = digitos.Select((digito, i) => (digito - '0') * (digitos.Length + 1 - i)).Sum() * 10 % 11;
        return resto == 10 ? 0 : resto;
    }
}
