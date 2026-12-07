namespace Unifesspa.UniPlus.Regras.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Recusa relativa a uma condição, com sua posição e o tipo esperado do valor.</summary>
public sealed record RecusaDaCondicao(int Clausula, int Condicao, FieldError NaCondicao, TipoDeValorEsperado? TipoEsperado);
