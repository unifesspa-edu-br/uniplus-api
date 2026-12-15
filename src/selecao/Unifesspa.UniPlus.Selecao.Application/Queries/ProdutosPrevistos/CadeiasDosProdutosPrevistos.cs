namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os atos do processo agrupados pelo item do edital que cumprem: a publicação original de cada ciclo do item
/// e a sequência de atos que corrigem cada uma.
/// </summary>
/// <remarks>
/// A publicação original é o ato do produto que não corrige outro, uma por ciclo; a correção de uma lista
/// publicada é um novo ato ligado ao anterior (ADR-0103), e por isso não disputa o lugar da
/// original. Que a correção carregue ou não o item não muda a cadeia: ela se segue pela relação
/// entre os atos. O item é reconhecido pela identidade estável que o ato guarda, e não pelo <c>Id</c> do
/// produto, que muda entre versões do edital.
/// </remarks>
internal sealed class CadeiasDosProdutosPrevistos
{
    private readonly Dictionary<OcorrenciaDaPublicacao, IReadOnlyList<AtoDoProcesso>> _publicacoesOriginais;
    private readonly ILookup<Guid, AtoDoProcesso> _corrigidosPor;
    private readonly AtoDoProcesso[] _atos;

    private CadeiasDosProdutosPrevistos(Dictionary<OcorrenciaDaPublicacao, IReadOnlyList<AtoDoProcesso>> publicacoesOriginais, ILookup<Guid, AtoDoProcesso> corrigidosPor, AtoDoProcesso[] atos)
    {
        _publicacoesOriginais = publicacoesOriginais;
        _corrigidosPor = corrigidosPor;
        _atos = atos;
    }

    public static CadeiasDosProdutosPrevistos De(IEnumerable<AtoDoProcesso> atos)
    {
        ArgumentNullException.ThrowIfNull(atos);

        AtoDoProcesso[] doProcesso = [.. atos];
        Dictionary<OcorrenciaDaPublicacao, IReadOnlyList<AtoDoProcesso>> originais = doProcesso
            .Where(static a => a.OcorrenciaDaPublicacao is not null && a.AtoCorrigidoId is null)
            .GroupBy(static a => a.OcorrenciaDaPublicacao!)
            .ToDictionary(static g => g.Key, static g => UmaPorCiclo(g));
        ILookup<Guid, AtoDoProcesso> corrigidosPor = doProcesso
            .Where(static a => a.AtoCorrigidoId is not null)
            .ToLookup(static a => a.AtoCorrigidoId!.Value);

        return new CadeiasDosProdutosPrevistos(originais, corrigidosPor, doProcesso);
    }

    public AtoDoProcesso? OriginalDoAto(IdentidadeDoItemDoEdital item, Guid atoId) =>
        _publicacoesOriginais.Where(par => par.Key.ItemDoEdital == item.Chave)
            .SelectMany(static par => par.Value)
            .FirstOrDefault(original => original.Id == atoId || CorrecoesDe(original).Any(a => a.Id == atoId));

    public bool PreliminarFechado(AtoDoProcesso original, Func<bool> fechamentoSemContexto)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(fechamentoSemContexto);
        if (original.PublicacaoComContexto?.Contexto is not { } contexto)
        {
            return fechamentoSemContexto();
        }

        return _atos.Any(a => a.PublicacaoComContexto?.Contexto?.ChamadaId == contexto.ChamadaId
            && a.ProcessoSeletivoId == original.ProcessoSeletivoId
            && a.PreliminaresDoDefinitivo.Any(p => p.AtoPreliminarId == original.Id));
    }

    // O índice único garante uma publicação original por item e ciclo; se o dado vier repetido, vale a mais antiga.
    private static IReadOnlyList<AtoDoProcesso> UmaPorCiclo(IEnumerable<AtoDoProcesso> originaisDoItem) =>
        [.. originaisDoItem
            .GroupBy(static a => CicloDaPublicacao(a))
            .OrderBy(static g => g.Key)
            .Select(static g => g.OrderBy(static a => a.PublicadoEm).ThenBy(static a => a.OrdemDeRegistro).First())];

    /// <summary>O ato que publicou o item no primeiro ciclo; nulo enquanto ele nunca foi publicado.</summary>
    public AtoDoProcesso? PrimeiraPublicacaoDe(OcorrenciaDaPublicacao ocorrencia) =>
        PublicacoesOriginaisDe(ocorrencia).FirstOrDefault(static a => CicloDaPublicacao(a) == PublicacaoDoItemDoEdital.PrimeiroCiclo);

    internal static int CicloDaPublicacao(AtoDoProcesso ato) =>
        (ato.PublicacaoComContexto?.Ciclo ?? ato.CicloDoItem)!.Value;

    // O registro local inclui o ato ainda pendente de confirmação pelo registro central.
    public HashSet<IdentidadeDoItemDoEdital> ItensPublicados(ConfiguracaoPublicada configuracao) =>
        [.. IdentidadeDoItemDoEdital.Dos(configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas).Values
            .Where(item => PrimeiraPublicacaoDe(OcorrenciaDaPublicacao.DoItem(item.Chave)) is not null)];

    /// <summary>A publicação original do item em cada ciclo em que saiu, do mais antigo para o mais recente.</summary>
    public IReadOnlyList<AtoDoProcesso> PublicacoesOriginaisDe(OcorrenciaDaPublicacao ocorrencia)
    {
        ArgumentNullException.ThrowIfNull(ocorrencia);

        return _publicacoesOriginais.GetValueOrDefault(ocorrencia) ?? [];
    }

    /// <summary>Os atos que corrigem a publicação original dada, do mais antigo para o mais recente.</summary>
    public IReadOnlyList<AtoDoProcesso> CorrecoesDe(AtoDoProcesso publicacaoOriginal)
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

    /// <summary>A publicação original de cada ciclo e as correções, dos itens dados.</summary>
    public IEnumerable<AtoDoProcesso> AtosDe(IEnumerable<IdentidadeDoItemDoEdital> itens)
    {
        ArgumentNullException.ThrowIfNull(itens);

        return itens.Distinct().SelectMany(CadeiaDoItem);
    }

    private AtoDoProcesso? CorrecaoAindaNaoVista(AtoDoProcesso corrigido, HashSet<Guid> vistos) =>
        _corrigidosPor[corrigido.Id]
            .Where(a => !vistos.Contains(a.Id))
            .OrderBy(static a => a.PublicadoEm)
            .ThenBy(static a => a.OrdemDeRegistro)
            .FirstOrDefault();

    private IEnumerable<AtoDoProcesso> CadeiaDoItem(IdentidadeDoItemDoEdital item) =>
        PublicacoesOriginaisDe(OcorrenciaDaPublicacao.DoItem(item.Chave)).SelectMany(original => (IEnumerable<AtoDoProcesso>)[original, .. CorrecoesDe(original)]);
}
