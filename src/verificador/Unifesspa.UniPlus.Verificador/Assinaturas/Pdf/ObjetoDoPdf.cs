namespace Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

using Unifesspa.UniPlus.Verificador.Pdf;

/// <param name="Inicio">A posição, no arquivo, do primeiro algarismo do número do objeto.</param>
public sealed record ObjetoDoPdf(int Numero, int Inicio, ValorDoPdf Valor);
