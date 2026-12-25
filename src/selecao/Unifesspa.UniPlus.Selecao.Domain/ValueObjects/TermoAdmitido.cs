namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um termo que o formulário de inscrição da versão fixada exige, com a versão e o hash em que o
/// candidato o aceita. O aceite que a inscrição grava tem de ser exatamente este.
/// </summary>
/// <param name="VersaoId">A versão do termo.</param>
/// <param name="HashVersao">O hash do texto dessa versão.</param>
/// <param name="Nome">O nome do termo, que a pessoa lê na recusa por falta de aceite.</param>
public sealed record TermoAdmitido(Guid VersaoId, string HashVersao, string Nome);
