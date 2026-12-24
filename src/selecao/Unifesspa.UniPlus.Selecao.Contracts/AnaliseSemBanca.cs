namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Uma análise sem banca.</summary>
/// <param name="EtapaId">A etapa em que a análise acontece; nula quando ela acontece na própria fase.</param>
/// <param name="Rotulo">O nome do tipo de banca, como o edital o publicou.</param>
public sealed record AnaliseSemBanca(Guid? EtapaId, string Rotulo);
