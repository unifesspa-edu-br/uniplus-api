namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;

/// <summary>As pessoas que concorrem às vagas de uma oferta.</summary>
/// <param name="Grupos">Na ordem da classificação: uma pessoa, ou todas as que empataram sem critério que as separe.</param>
/// <param name="Modalidades">As modalidades em que cada pessoa concorre.</param>
internal sealed record PessoasDaOferta(IReadOnlyList<IReadOnlyList<Guid>> Grupos, IReadOnlyDictionary<Guid, IReadOnlySet<string>> Modalidades);
