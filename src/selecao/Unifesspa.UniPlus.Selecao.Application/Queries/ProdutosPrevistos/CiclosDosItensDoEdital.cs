namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O ciclo em que cada item que o edital declara publicar está: a mesma resposta para a consulta dos itens e para a
/// publicação.
/// </summary>
/// <remarks>
/// <para>
/// O primeiro resultado do item é o ciclo 1. Uma retificação que declara novo resultado para um item já publicado abre o
/// ciclo seguinte, que fica aberto até o item ser publicado de novo e substitui a publicação do ciclo anterior. Várias
/// declarações antes da nova publicação abrem um só ciclo, e declaração de item que nunca saiu não abre ciclo.
/// </para>
/// <para>
/// A declaração é posterior à publicação quando a ordem de registro do ato da retificação é maior que a do ato
/// publicado. Instantes não servem: o relógio pode voltar.
/// </para>
/// </remarks>
internal sealed class CiclosDosItensDoEdital
{
    private readonly ILookup<string, long> _ordensDasDeclaracoes;

    public CiclosDosItensDoEdital(CadeiasDosProdutosPrevistos cadeias, IEnumerable<CicloNovoDeclaradoNaVersao> declaracoes)
    {
        ArgumentNullException.ThrowIfNull(cadeias);
        ArgumentNullException.ThrowIfNull(declaracoes);

        Cadeias = cadeias;
        _ordensDasDeclaracoes = declaracoes.ToLookup(static d => d.Item.Chave, static d => d.OrdemDeRegistroDoAtoDaRetificacao, StringComparer.Ordinal);
    }

    /// <summary>Os atos do processo agrupados por item e ciclo, de onde os ciclos saem.</summary>
    public CadeiasDosProdutosPrevistos Cadeias { get; }

    public CicloVigenteDoItem CicloVigenteDe(OcorrenciaDaPublicacao ocorrencia)
    {
        ArgumentNullException.ThrowIfNull(ocorrencia);

        IReadOnlyList<AtoDoProcesso> publicacoes = Cadeias.PublicacoesOriginaisDe(ocorrencia);
        if (publicacoes.Count == 0)
        {
            return new(PublicacaoDoItemDoEdital.PrimeiroCiclo, null, null);
        }

        AtoDoProcesso ultima = publicacoes[^1];

        return DeclaradoDepoisDe(ocorrencia, ultima)
            ? new(ultima.CicloDaPublicacao!.Value + 1, null, ultima)
            : new(ultima.CicloDaPublicacao!.Value, ultima, SubstituidaPor(publicacoes, ultima));
    }

    /// <summary>
    /// O ato que vale hoje para o item: a última correção da publicação do ciclo vigente, ou a própria publicação quando não há correção; nulo
    /// enquanto o ciclo está aberto.
    /// </summary>
    public AtoDoProcesso? AtoVigenteDe(OcorrenciaDaPublicacao ocorrencia) =>
        CicloVigenteDe(ocorrencia).Publicacao is { } original ? Cadeias.Correcoes.CadeiaDaPublicacao(original)[^1] : null;

    /// <summary>As publicações originais dos ciclos que o ciclo vigente do item substituiu, da mais antiga à mais nova.</summary>
    public IReadOnlyList<AtoDoProcesso> PublicacoesSubstituidasDe(OcorrenciaDaPublicacao ocorrencia)
    {
        int vigente = CicloVigenteDe(ocorrencia).Numero;

        return [.. Cadeias.PublicacoesOriginaisDe(ocorrencia).Where(a => a.CicloDaPublicacao!.Value < vigente)];
    }

    public bool PreliminarFechado(AtoDoProcesso original, Guid produtoId, ConfiguracaoPublicada configuracao) =>
        original.PublicacaoComContexto?.Contexto is { } contexto
            ? FechadoPelaMesmaChamada(original, contexto.ChamadaId)
            : FechadoPelaConfiguracaoPublicada(produtoId, configuracao);

    private bool FechadoPelaMesmaChamada(AtoDoProcesso original, Guid chamadaId) =>
        Cadeias.AtosDaChamada(original.ProcessoSeletivoId, chamadaId)
            .Any(ato => ato.PreliminaresDoDefinitivo.Any(preliminar => preliminar.AtoPreliminarId == original.Id));

    private bool FechadoPelaConfiguracaoPublicada(Guid produtoId, ConfiguracaoPublicada configuracao)
    {
        Dictionary<Guid, IdentidadeDoItemDoEdital> itens = IdentidadeDoItemDoEdital.Dos(configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas);
        return PreliminaresDaMateria.DefinitivosQueFecham(configuracao, produtoId)
            .Any(definitivo => CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(itens[definitivo].Chave)).EstaPublicado);
    }

    // A declaração é do item: vale para a publicação de cada chamada e banca dele.
    private bool DeclaradoDepoisDe(OcorrenciaDaPublicacao ocorrencia, AtoDoProcesso publicacao) =>
        _ordensDasDeclaracoes[ocorrencia.ItemDoEdital].Any(ordem => ordem > publicacao.OrdemDeRegistro);

    private static AtoDoProcesso? SubstituidaPor(IReadOnlyList<AtoDoProcesso> publicacoes, AtoDoProcesso publicacao) =>
        publicacao.IdDaPublicacaoSubstituida is { } substituida
            ? publicacoes.FirstOrDefault(a => a.Id == substituida)
            : null;
}
