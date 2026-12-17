namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authentication;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>CPFs fictícios com dígitos verificadores válidos, calculados a partir de nove dígitos escolhidos pelo teste.</summary>
internal static class CpfDeTeste
{
    internal static string Digitos(string nove)
    {
        string comPrimeiro = nove + DigitoVerificador(nove);
        return comPrimeiro + DigitoVerificador(comPrimeiro);
    }

    internal static Cpf Gerar(string nove) => Cpf.Criar(Digitos(nove)).Value!;

    private static int DigitoVerificador(string digitos)
    {
        int soma = 0;
        for (int posicao = 0; posicao < digitos.Length; posicao++)
        {
            soma += (digitos[posicao] - '0') * (digitos.Length + 1 - posicao);
        }

        int resto = soma % 11;
        return resto < 2 ? 0 : 11 - resto;
    }
}
