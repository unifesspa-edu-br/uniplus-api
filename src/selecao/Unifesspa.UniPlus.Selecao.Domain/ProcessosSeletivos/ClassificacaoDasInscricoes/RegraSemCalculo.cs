namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

/// <summary>Uma regra da versão publicada que a classificação não sabe calcular.</summary>
/// <param name="Local">Onde o edital a usa, em texto que completa uma frase: «na 1ª regra de eliminação».</param>
public sealed record RegraSemCalculo(string Codigo, string Versao, MotivoDaFaltaDeCalculo Motivo, string Local);
