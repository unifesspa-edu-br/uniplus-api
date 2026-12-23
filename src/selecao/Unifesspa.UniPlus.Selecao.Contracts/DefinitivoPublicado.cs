namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>A resposta sobre o resultado definitivo de um processo.</summary>
/// <param name="Situacao">Se há resultado publicado e se ele tem o cálculo da classificação.</param>
/// <param name="Classificacao">Preenchida só em <see cref="SituacaoDoDefinitivo.ComCalculo"/>.</param>
public sealed record DefinitivoPublicado(SituacaoDoDefinitivo Situacao, ClassificacaoDefinitiva? Classificacao);
