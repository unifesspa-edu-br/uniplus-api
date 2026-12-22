namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

/// <summary>Uma regra da versão publicada que a classificação não sabe calcular.</summary>
public sealed record RegraSemCalculo(string Codigo, string Versao, MotivoDaFaltaDeCalculo Motivo);
