namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.Text.Json.Serialization;

/// <summary>
/// Proposta no julgamento de um recurso. O corpo é um objeto vazio: o campo que a proposta não aceita é recusado, para não ser
/// descartado em silêncio.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RegistrarPropostaDoJulgamentoRequest;
