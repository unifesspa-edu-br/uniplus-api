namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Regras.Enums;

/// <summary>As análises de um lugar para quem foi convocado numa modalidade: uma por tipo e categorias de documento.</summary>
/// <param name="ComBanca">As que têm banca que atende a modalidade.</param>
/// <param name="SemBanca">O tipo de cada uma em que nenhuma banca do edital atende a modalidade.</param>
internal sealed record AnalisesDaModalidade(IReadOnlyList<AnaliseComBancas> ComBanca, IReadOnlyList<TipoDeBanca> SemBanca);
