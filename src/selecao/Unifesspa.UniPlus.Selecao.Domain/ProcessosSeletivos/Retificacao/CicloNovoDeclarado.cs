namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um item do edital que o pedido de retificação declara como novo ciclo do resultado preliminar: o lugar, pela chave
/// local da fase ou da etapa (exatamente uma das duas), o tipo de ato e o papel. A declaração só diz onde o item está
/// no pedido; a identidade do item no edital se conhece lendo a versão publicada (<see cref="ItemNaVersao"/>).
/// </summary>
public sealed record CicloNovoDeclarado
{
    private const string ListaNoPedido = "ciclosNovos";

    private readonly ChaveLocal? _faseChave;
    private readonly ChaveLocal? _etapaChave;

    private CicloNovoDeclarado(int posicao, ChaveLocal? faseChave, ChaveLocal? etapaChave, string atoCodigo, PapelDaPublicacaoPrevista papel)
    {
        Posicao = posicao;
        _faseChave = faseChave;
        _etapaChave = etapaChave;
        AtoCodigo = atoCodigo;
        Papel = papel;
    }

    /// <summary>A posição do item na lista do pedido, de zero em diante.</summary>
    public int Posicao { get; }

    public string AtoCodigo { get; }

    public PapelDaPublicacaoPrevista Papel { get; }

    /// <summary>O caminho do item no pedido, para as recusas que o apontam.</summary>
    public string Caminho => CaminhoDoItem(Posicao);

    /// <summary>Confere a forma de um item do pedido, acumulando as recusas (ADR-0125) no caminho do item.</summary>
    public static Result<CicloNovoDeclarado> Criar(
        int posicao, string? faseChave, string? etapaChave, string? atoCodigo, PapelDaPublicacaoPrevista? papel)
    {
        string caminho = CaminhoDoItem(posicao);
        List<FieldError> recusas = [];
        ChaveLocal? fase = LerChave(faseChave, $"{caminho}.faseChave", recusas);
        ChaveLocal? etapa = LerChave(etapaChave, $"{caminho}.etapaChave", recusas);
        ConferirExatamenteUmLugar(faseChave, etapaChave, caminho, recusas);
        ConferirAtoCodigo(atoCodigo, caminho, recusas);
        ConferirPapel(papel, caminho, recusas);

        return recusas.Count > 0
            ? Result<CicloNovoDeclarado>.ValidationFailure(recusas)
            : Result<CicloNovoDeclarado>.Success(new(posicao, fase, etapa, atoCodigo!, papel!.Value));
    }

    /// <summary>
    /// A identidade do item na versão publicada: a fase ou a etapa com a chave declarada e, nela, o produto do tipo de
    /// ato e do papel declarados. Nulo quando a fase, a etapa ou o produto não existe na versão.
    /// </summary>
    public IdentidadeDoItemDoEdital? ItemNaVersao(IReadOnlyCollection<FaseCronograma> fases, IReadOnlyCollection<EtapaProcesso> etapas)
    {
        ArgumentNullException.ThrowIfNull(fases);
        ArgumentNullException.ThrowIfNull(etapas);

        return _faseChave is { } chaveDaFase ? ItemDaFase(fases, chaveDaFase) : ItemDaEtapa(etapas, _etapaChave!.Value);
    }

    /// <summary>Se é o mesmo item do edital que o outro declara: o mesmo lugar, tipo de ato e papel.</summary>
    internal bool DeclaraOMesmoItemQue(CicloNovoDeclarado outro) =>
        _faseChave == outro._faseChave && _etapaChave == outro._etapaChave
        && Papel == outro.Papel && string.Equals(AtoCodigo, outro.AtoCodigo, StringComparison.Ordinal);

    public static string CaminhoDoItem(int posicao) => $"{ListaNoPedido}[{posicao}]";

    private IdentidadeDoItemDoEdital? ItemDaFase(IReadOnlyCollection<FaseCronograma> fases, ChaveLocal chave)
    {
        FaseCronograma? fase = fases.FirstOrDefault(f => f.Chave == chave);
        ProdutoDaFase? produto = fase?.Produtos.FirstOrDefault(p => string.Equals(p.AtoCodigo, AtoCodigo, StringComparison.Ordinal) && p.Papel == Papel);

        return fase is null || produto is null ? null : IdentidadeDoItemDoEdital.DaFase(fase, produto);
    }

    private IdentidadeDoItemDoEdital? ItemDaEtapa(IReadOnlyCollection<EtapaProcesso> etapas, ChaveLocal chave)
    {
        EtapaProcesso? etapa = etapas.FirstOrDefault(e => e.Chave == chave);
        ProdutoDaEtapa? produto = etapa?.Produtos.FirstOrDefault(p => string.Equals(p.AtoCodigo, AtoCodigo, StringComparison.Ordinal) && p.Papel == Papel);

        return etapa is null || produto is null ? null : IdentidadeDoItemDoEdital.DaEtapa(etapa, produto);
    }

    private static ChaveLocal? LerChave(string? valor, string campo, List<FieldError> recusas)
    {
        if (valor is null)
        {
            return null;
        }

        Result<ChaveLocal> chave = ChaveLocal.Criar(valor);
        if (chave.IsFailure)
        {
            recusas.Add(new(campo, chave.Error!));
            return null;
        }

        return chave.Value;
    }

    private static void ConferirExatamenteUmLugar(string? faseChave, string? etapaChave, string caminho, List<FieldError> recusas)
    {
        if ((faseChave is null) == (etapaChave is null))
        {
            recusas.Add(new(caminho, new DomainError(
                CodigosDeValidacao.Regra,
                "Informe exatamente uma das chaves do lugar do ciclo novo: a da fase ou a da etapa.")));
        }
    }

    private static void ConferirAtoCodigo(string? atoCodigo, string caminho, List<FieldError> recusas)
    {
        if (string.IsNullOrEmpty(atoCodigo) || atoCodigo.Length > AtoDoProcesso.TipoCodigoMaxLength)
        {
            recusas.Add(new($"{caminho}.atoCodigo", new DomainError(
                CodigosDeValidacao.Tamanho,
                $"O código do tipo de ato do ciclo novo é obrigatório e tem até {AtoDoProcesso.TipoCodigoMaxLength} caracteres.")));
        }
    }

    private static void ConferirPapel(PapelDaPublicacaoPrevista? papel, string caminho, List<FieldError> recusas)
    {
        if (papel is null || !Enum.IsDefined(papel.Value))
        {
            recusas.Add(new($"{caminho}.papel", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe o papel do resultado do ciclo novo.")));
        }
    }
}
