namespace Unifesspa.UniPlus.Configuracao.Application.DTOs;

/// <summary>
/// Um tipo de fase do conjunto fechado (UNI-REQ-0139). Existe para que o cliente
/// descubra os códigos em runtime, em vez de manter uma cópia deles — uma cópia envelhece
/// sem avisar, e o drift só aparece como requisição recusada, do lado de quem preencheu o
/// formulário corretamente.
/// </summary>
public sealed record TipoFaseVocabularioDto(
    string Codigo,
    string Nome);
