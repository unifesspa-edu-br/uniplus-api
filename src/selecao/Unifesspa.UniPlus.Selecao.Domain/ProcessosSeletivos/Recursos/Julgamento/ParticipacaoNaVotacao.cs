namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>A participação de uma pessoa na votação de uma proposta.</summary>
/// <param name="Funcao">A função por que a pessoa vota ou votou; nula quando ela não tem lugar com voto.</param>
/// <param name="Voto">O sentido do voto dela que conta; nulo quando ela não votou.</param>
/// <param name="PodeVotar">Se, no instante, ela pode votar ou mudar o próprio voto.</param>
public sealed record ParticipacaoNaVotacao(FuncaoNaBanca? Funcao, SentidoDoMotivo? Voto, bool PodeVotar);
