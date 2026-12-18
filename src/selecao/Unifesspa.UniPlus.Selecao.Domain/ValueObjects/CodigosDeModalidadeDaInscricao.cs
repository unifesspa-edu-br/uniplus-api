namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record CodigosDeModalidadeDaInscricao(IReadOnlyList<string> Primeira, IReadOnlyList<string> Segunda)
{
    public IEnumerable<string> Todos => Primeira.Concat(Segunda);

    public override string ToString() => nameof(CodigosDeModalidadeDaInscricao);
}
