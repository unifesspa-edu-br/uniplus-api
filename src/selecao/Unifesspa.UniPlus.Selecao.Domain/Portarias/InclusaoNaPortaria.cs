namespace Unifesspa.UniPlus.Selecao.Domain.Portarias;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que entra na portaria com uma pessoa: a conta, o termo, a análise pela qual é incluída e quem a inclui.</summary>
public sealed record InclusaoNaPortaria(PessoaDaBanca Pessoa, Guid TermoId, Guid AnaliseId, PessoaDaBanca Autora, DateTimeOffset Instante);
