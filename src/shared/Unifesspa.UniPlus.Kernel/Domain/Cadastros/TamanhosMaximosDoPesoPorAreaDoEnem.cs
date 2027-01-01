namespace Unifesspa.UniPlus.Kernel.Domain.Cadastros;

/// <summary>Precisão das colunas do cadastro de pesos por área do ENEM.</summary>
public static class TamanhosMaximosDoPesoPorAreaDoEnem
{
    public const int DigitosDoPeso = 4;
    public const int CasasDoPeso = 2;
    public const int DigitosDoCorte = 7;
    public const int CasasDoCorte = 3;
    public const decimal CorteMaximo = EscalaDaNotaDoEnem.Maxima;
    public const decimal PesoMaximo = 99.99m;
}
