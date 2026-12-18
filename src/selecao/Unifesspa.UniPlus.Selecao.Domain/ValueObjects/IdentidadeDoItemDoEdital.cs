namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Entities;

using Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// O que identifica um item que o edital declara publicar, entre versões de configuração: onde ele está,
/// o tipo de ato e o papel no ciclo recursal.
/// </summary>
/// <remarks>
/// <para>
/// O <c>Id</c> do produto não serve a isso: ele é identidade dentro de uma versão, e muda sem que o item
/// mude quando a redefinição do cronograma recria os produtos de uma fase, ou quando o item
/// é removido e declarado de novo. O ato publicado, que precisa reconhecer o mesmo item na versão
/// seguinte, guarda esta identidade.
/// </para>
/// <para>
/// O lugar é o tipo de fase de origem da fase, única no cronograma, ou o <c>Id</c> da etapa, que a
/// reidratação da configuração preserva. O nome da etapa e o código da fase são rótulos editoriais; a
/// ordem muda quando o cronograma desloca as fases.
/// </para>
/// </remarks>
public sealed record IdentidadeDoItemDoEdital
{
    public const int ChaveMaxLength = 160;

    private const string SemPapel = "-";
    private const string PrefixoDaFase = "fase:";
    private const string PrefixoDaEtapa = "etapa:";
    private const char SeparadorDaChave = '|';
    private const int TamanhoDaIdentidade = 36;

    private IdentidadeDoItemDoEdital(string lugar, string atoCodigo, PapelDaPublicacaoPrevista? papel)
    {
        Lugar = lugar;
        AtoCodigo = atoCodigo;
        Papel = papel;
    }

    public string Lugar { get; }

    public string AtoCodigo { get; }

    public PapelDaPublicacaoPrevista? Papel { get; }

    /// <summary>A forma gravada no ato publicado: o par lugar, tipo de ato e papel, numa só chave.</summary>
    public string Chave => $"{Lugar}{SeparadorDaChave}{AtoCodigo}{SeparadorDaChave}{(Papel is { } papel ? papel.Codigo() : SemPapel)}";

    public static IdentidadeDoItemDoEdital DaFase(FaseCronograma fase, ProdutoDaFase produto)
    {
        ArgumentNullException.ThrowIfNull(fase);
        ArgumentNullException.ThrowIfNull(produto);

        return DaFase(fase.TipoFaseOrigemId, produto.AtoCodigo, produto.Papel);
    }

    /// <summary>O item que a fase de origem publica, pelo tipo de ato e pelo papel, sem precisar da fase nem do produto.</summary>
    public static IdentidadeDoItemDoEdital DaFase(Guid tipoFaseOrigemId, string atoCodigo, PapelDaPublicacaoPrevista? papel)
    {
        ArgumentNullException.ThrowIfNull(atoCodigo);

        return new($"{PrefixoDaFase}{tipoFaseOrigemId:D}", atoCodigo, papel);
    }

    public static IdentidadeDoItemDoEdital DaEtapa(EtapaProcesso etapa, ProdutoDaEtapa produto)
    {
        ArgumentNullException.ThrowIfNull(etapa);
        ArgumentNullException.ThrowIfNull(produto);

        return new($"{PrefixoDaEtapa}{etapa.Id:D}", produto.AtoCodigo, produto.Papel);
    }

    public static IdentidadeDoItemDoEdital DaChaveGravada(string chave) =>
        TentarDaChaveGravada(chave) ?? throw new ArgumentException("A chave do item do edital é inválida.", nameof(chave));

    /// <summary>A identidade que a chave gravada escreve, ou nula quando a chave não tem a forma de <see cref="Chave"/>.</summary>
    public static IdentidadeDoItemDoEdital? TentarDaChaveGravada(string chave)
    {
        ArgumentNullException.ThrowIfNull(chave);
        string[] partes = chave.Split(SeparadorDaChave);
        if (partes.Length != 3 || LugarGravadoNaChave(chave) is null || partes[1].Length == 0 || partes[1].Any(char.IsWhiteSpace) || chave.Length > ChaveMaxLength)
        {
            return null;
        }

        return TentarPapelGravado(partes[2], out PapelDaPublicacaoPrevista? papel) ? new(partes[0], partes[1], papel) : null;
    }

    private static bool TentarPapelGravado(string texto, out PapelDaPublicacaoPrevista? papel)
    {
        papel = Enum.GetValues<PapelDaPublicacaoPrevista>().Cast<PapelDaPublicacaoPrevista?>().FirstOrDefault(valor => valor!.Value.Codigo() == texto);

        return texto == SemPapel || papel is not null;
    }

    /// <summary>
    /// O lugar que uma chave gravada declara: a fase de origem ou a etapa, com exatamente uma das duas identidades
    /// preenchida. Só reconhece a chave na forma que <see cref="Chave"/> escreve: o prefixo do lugar, a identidade na forma
    /// <c>D</c> em minúsculas e o separador. Qualquer outra forma devolve nulo, e a identidade vazia é devolvida como vazia.
    /// </summary>
    public static (Guid? TipoFaseOrigemId, Guid? EtapaProcessoId)? LugarGravadoNaChave(string chave)
    {
        ArgumentNullException.ThrowIfNull(chave);

        if (IdentidadeDoLugar(chave, PrefixoDaFase) is { } fase)
        {
            return (fase, null);
        }

        return IdentidadeDoLugar(chave, PrefixoDaEtapa) is { } etapa ? (null, etapa) : null;
    }

    private static Guid? IdentidadeDoLugar(string chave, string prefixo)
    {
        ReadOnlySpan<char> depoisDoPrefixo = chave.StartsWith(prefixo, StringComparison.Ordinal) ? chave.AsSpan(prefixo.Length) : default;
        if (depoisDoPrefixo.Length <= TamanhoDaIdentidade || depoisDoPrefixo[TamanhoDaIdentidade] != SeparadorDaChave)
        {
            return null;
        }

        ReadOnlySpan<char> texto = depoisDoPrefixo[..TamanhoDaIdentidade];

        return Guid.TryParseExact(texto, "D", out Guid identidade) && texto.Equals(identidade.ToString("D"), StringComparison.Ordinal)
            ? identidade
            : null;
    }

    /// <summary>A identidade de cada produto do cronograma, pelo <c>Id</c> que ele tem naquele cronograma.</summary>
    public static Dictionary<Guid, IdentidadeDoItemDoEdital> Dos(
        IEnumerable<FaseCronograma> fases,
        IEnumerable<EtapaProcesso> etapas)
    {
        ArgumentNullException.ThrowIfNull(fases);
        ArgumentNullException.ThrowIfNull(etapas);

        return fases.SelectMany(static f => f.Produtos.Select(p => (p.Id, Item: DaFase(f, p))))
            .Concat(etapas.SelectMany(static e => e.Produtos.Select(p => (p.Id, Item: DaEtapa(e, p)))))
            .ToDictionary(static i => i.Id, static i => i.Item);
    }
}
