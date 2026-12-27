namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed record ContextoDasNotasDaProposta(
    IReadOnlyList<EdicaoDoEnemDaNota> EdicoesIndicadas, IReadOnlyList<AvaliacaoParaProposta> Avaliacoes)
{
    public Guid EtapaProcessoId { get; init; }
    public DomainError? Impedimento { get; init; }
    public override string ToString() => nameof(ContextoDasNotasDaProposta);
}

public sealed record AvaliacaoParaProposta(
    EdicaoDoEnemDaNota Edicao, Guid OfertaCursoId, string GrupoAreaEnemCodigo, AvaliacaoVigente? Preliminar, AvaliacaoVigente? Vigente,
    IReadOnlyList<PesoDaArea> Pesos, bool TodasAsLinhasEliminadasNoCurso)
{
    public override string ToString() => nameof(AvaliacaoParaProposta);
}
