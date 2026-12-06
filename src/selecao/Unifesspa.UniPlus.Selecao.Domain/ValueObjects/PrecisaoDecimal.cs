namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Confere se um decimal cabe na precisão declarada.</summary>
public static class PrecisaoDecimal
{
    public const int DigitosDeEtapaEPrazo = 18;
    public const int CasasDeEtapaEPrazo = 4;
    public const int DigitosDaFracaoDeAtendimento = 5;
    public const int CasasDaFracaoDeAtendimento = 4;
    public static string LimiteDeEtapaEPrazo =>
        $"{DigitosDeEtapaEPrazo - CasasDeEtapaEPrazo} dígitos inteiros e {CasasDeEtapaEPrazo} casas decimais";

    public static int CasasDe(decimal valor) => (decimal.GetBits(valor)[3] >> 16) & 0xFF;

    public static bool Cabe(decimal? valor, int digitos, int casas)
    {
        if (valor is null)
        {
            return true;
        }

        decimal limite = LimiteDaParteInteira(digitos, casas);

        return CasasDe(valor.Value) <= casas
            && valor.Value > -limite && valor.Value < limite;
    }

    public static bool CabePeloValor(decimal valor, int digitos, int casas)
    {
        decimal limite = LimiteDaParteInteira(digitos, casas);
        return Math.Round(valor, casas) == valor && valor > -limite && valor < limite;
    }

    private static decimal LimiteDaParteInteira(int digitos, int casas)
    {
        decimal limite = 1m;
        for (int i = 0; i < digitos - casas; i++)
        {
            limite *= 10m;
        }
        return limite;
    }

    public static FieldError? Recusa(decimal? valor, int digitos, int casas, string campo, string mensagem) =>
        Cabe(valor, digitos, casas) ? null : new(campo, new DomainError(CodigosDeValidacao.Formato, mensagem));
}
