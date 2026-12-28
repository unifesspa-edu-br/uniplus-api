namespace Unifesspa.UniPlus.Selecao.Domain.Portarias;

/// <summary>O que a composição da banca mostra de uma portaria: o número e, nela, o identificador de cada conta designada.</summary>
public sealed record PortariaCitada(Guid PortariaId, string Numero, IReadOnlyList<PessoaCitada> Pessoas);
