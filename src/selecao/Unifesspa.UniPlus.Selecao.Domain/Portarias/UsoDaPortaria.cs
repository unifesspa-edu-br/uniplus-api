namespace Unifesspa.UniPlus.Selecao.Domain.Portarias;

/// <summary>Uma designação que cita a portaria.</summary>
/// <param name="BancaDeclaradaId">A banca da versão publicada: a própria, ou a de origem da banca que a unidade cadastrou.</param>
/// <param name="Registrada">Se a designação já foi confirmada.</param>
public sealed record UsoDaPortaria(Guid BancaDeclaradaId, bool Registrada);
