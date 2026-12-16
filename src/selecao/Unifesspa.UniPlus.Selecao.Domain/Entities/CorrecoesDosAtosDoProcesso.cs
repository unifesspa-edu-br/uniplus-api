namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class CorrecoesDosAtosDoProcesso
{
    private readonly ILookup<Guid, AtoDoProcesso> _corrigidosPor;

    private CorrecoesDosAtosDoProcesso(ILookup<Guid, AtoDoProcesso> corrigidosPor) =>
        _corrigidosPor = corrigidosPor;

    public static CorrecoesDosAtosDoProcesso De(IEnumerable<AtoDoProcesso> atos)
    {
        ArgumentNullException.ThrowIfNull(atos);

        return new CorrecoesDosAtosDoProcesso(atos
            .Where(static a => a.AtoCorrigidoId is not null)
            .ToLookup(static a => a.AtoCorrigidoId!.Value));
    }

    /// <summary>A publicação original seguida de suas correções, da mais antiga para a mais recente.</summary>
    public IReadOnlyList<AtoDoProcesso> CadeiaDaPublicacao(AtoDoProcesso publicacaoOriginal) =>
        [publicacaoOriginal, .. SeguirAPartirDe(publicacaoOriginal)];

    /// <summary>Os atos que corrigem a publicação original dada, do mais antigo para o mais recente.</summary>
    public IReadOnlyList<AtoDoProcesso> SeguirAPartirDe(AtoDoProcesso publicacaoOriginal)
    {
        ArgumentNullException.ThrowIfNull(publicacaoOriginal);

        // A cadeia é linear, mas o guarda contra o ciclo mantém a consulta finita se o dado for corrompido.
        HashSet<Guid> vistos = [publicacaoOriginal.Id];
        List<AtoDoProcesso> correcoes = [];
        for (AtoDoProcesso? atual = CorrecaoAindaNaoVista(publicacaoOriginal, vistos); atual is not null; atual = CorrecaoAindaNaoVista(atual, vistos))
        {
            vistos.Add(atual.Id);
            correcoes.Add(atual);
        }

        return correcoes;
    }

    private AtoDoProcesso? CorrecaoAindaNaoVista(AtoDoProcesso corrigido, HashSet<Guid> vistos) =>
        _corrigidosPor[corrigido.Id]
            .Where(a => !vistos.Contains(a.Id))
            .OrderBy(static a => a.PublicadoEm)
            .ThenBy(static a => a.OrdemDeRegistro)
            .FirstOrDefault();
}
