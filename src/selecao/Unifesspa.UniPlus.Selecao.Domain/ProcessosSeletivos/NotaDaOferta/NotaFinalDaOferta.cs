namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;

/// <summary>
/// A nota final da pessoa candidata numa oferta de curso, já na precisão do edital. A nota sem o acréscimo do Fator de Atenuação das
/// Desigualdades de Acesso acompanha a nota final porque passa a valer quando a pessoa perde o direito a ele.
/// </summary>
public sealed record NotaFinalDaOferta(decimal Valor, decimal SemAcrescimo, bool AcrescimoAplicado);
