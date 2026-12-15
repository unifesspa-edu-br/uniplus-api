namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Enums;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um produto que uma <see cref="FaseCronograma"/> publica (0..*): o código do tipo de ato
/// e o papel que aquela publicação tem no ciclo recursal da fase.
/// </summary>
/// <remarks>
/// <para>
/// Deriva de <see cref="EntityBase"/> puro (sem soft-delete), mesmo padrão de
/// <see cref="BancaRequerida"/>: a configuração em rascunho é substituível por inteiro
/// (<see cref="ProcessoSeletivo.DefinirCronogramaFases"/>).
/// </para>
/// <para>
/// <b>Declara intenção, nunca estado.</b> O produto diz o que a fase publicará; não guarda
/// se já foi publicado, quando, nem por quem — isso é dado, e vive no ato registrado em
/// Publicações. Estado mutável dentro do snapshot congelado faria a mesma
/// <c>VersaoConfiguracao</c> significar coisas diferentes em momentos diferentes, que é o
/// que o regime append-only existe para impedir.
/// </para>
/// <para>
/// <b>O <see cref="EntityBase.Id"/> é congelado no envelope e preservado na reidratação</b>
/// (<see cref="Reidratar"/>), pelo mesmo motivo de <see cref="FaseCronograma.Reidratar"/>:
/// é contra a versão imutável que o ato publicado resolverá, de volta, a configuração de
/// recurso que lhe corresponde.
/// </para>
/// </remarks>
public sealed class ProdutoDaFase : EntityBase, IProdutoPublicado
{
    public Guid FaseCronogramaId { get; private set; }

    /// <summary>Código do tipo de ato publicado (ex.: <c>"GABARITO"</c>); com o papel, é a chave natural dentro da fase.</summary>
    public string AtoCodigo { get; private set; } = string.Empty;

    /// <summary>
    /// O papel da publicação no ciclo recursal da fase, ou <see langword="null"/> quando o
    /// ato não é resultado — a fase publica um aviso sem que isso a torne produtora de
    /// resultado.
    /// </summary>
    public PapelDaPublicacaoPrevista? Papel { get; private set; }

    /// <summary>Chave local da banca responsável, quando indicada.</summary>
    public string? BancaResponsavelChave { get; private set; }

    /// <summary>
    /// Identidade da banca que a chave cita, quando ela existe no processo. É sempre derivada da chave pelo processo
    /// (<see cref="ResolverBancas"/>): nunca vem do cliente nem sai no documento de troca.
    /// </summary>
    public Guid? BancaResponsavelId { get; private set; }

    private readonly ListaDasBancasQuePublicam<BancaDaPublicacaoDaFase> _bancasQuePublicam = [];

    /// <summary>As bancas que publicam esta publicação prevista, na ordem da lista. Lista vazia e lista omitida valem o mesmo.</summary>
    public IReadOnlyList<BancaDaPublicacaoDaFase> BancasQuePublicam => [.. _bancasQuePublicam.OrderBy(static banca => banca.Posicao)];

    private ProdutoDaFase() { }

    /// <summary>
    /// Cria o produto. Que o tipo de ato exista, esteja vigente e seja resultado no
    /// catálogo é I/O — resolvido em Application (ADR-0042), onde a view do tipo já está em
    /// mãos.
    /// </summary>
    public static ProdutoDaFase Criar(string atoCodigo, PapelDaPublicacaoPrevista? papel, string? bancaResponsavelChave = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(atoCodigo);

        return new ProdutoDaFase
        {
            AtoCodigo = atoCodigo,
            Papel = papel,
            BancaResponsavelChave = bancaResponsavelChave,
        };
    }

    /// <summary>
    /// Reidrata o produto a partir de uma <c>VersaoConfiguracao</c> congelada, preservando
    /// o <see cref="EntityBase.Id"/> — ver o <c>&lt;remarks&gt;</c> da classe.
    /// </summary>
    public static ProdutoDaFase Reidratar(Guid id, string atoCodigo, PapelDaPublicacaoPrevista? papel, BancasCongeladasDaPublicacaoPrevista? bancas = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(atoCodigo);
        if (id == Guid.Empty)
        {
            throw new ArgumentException("O produto reidratado deve declarar o Id congelado no envelope.", nameof(id));
        }

        BancasCongeladasDaPublicacaoPrevista congeladas = (bancas ?? BancasCongeladasDaPublicacaoPrevista.Nenhuma).Conferida();
        ProdutoDaFase produto = new() { Id = id, AtoCodigo = atoCodigo, Papel = papel };
        produto.Restaurar(congeladas);

        return produto;
    }

    private void Restaurar(BancasCongeladasDaPublicacaoPrevista congeladas)
    {
        BancaResponsavelChave = congeladas.ResponsavelChave;
        BancaResponsavelId = congeladas.ResponsavelId;
        RestaurarBancasQuePublicam(congeladas.QuePublicam);
    }

    private void RestaurarBancasQuePublicam(IReadOnlyList<BancaQuePublicaCongelada> congeladas)
    {
        for (int indice = 0; indice < congeladas.Count; indice++)
        {
            BancaDaPublicacaoDaFase banca = BancaDaPublicacaoDaFase.Criar(Id, congeladas[indice].Chave, indice + 1);
            banca.ResolverBanca(congeladas[indice].Id);
            _bancasQuePublicam.Add(banca);
        }
    }

    void IProdutoPublicado.AtualizarBanca(string? chave)
    {
        if (string.Equals(BancaResponsavelChave, chave, StringComparison.Ordinal))
        {
            return;
        }

        BancaResponsavelChave = chave;
        BancaResponsavelId = null;
    }

    /// <summary>
    /// Troca a lista das bancas que publicam pelas chaves dadas, na ordem dada. A linha de mesma chave continua a mesma e só muda de
    /// posição; a banca que a chave cita é derivada depois pelo processo.
    /// </summary>
    public void DefinirBancasQuePublicam(IReadOnlyList<ChaveLocal> chaves)
    {
        ArgumentNullException.ThrowIfNull(chaves);
        _bancasQuePublicam.Reconciliar(
            chaves,
            static linha => linha.Chave,
            (chave, posicao) => BancaDaPublicacaoDaFase.Criar(Id, chave, posicao),
            static (linha, posicao) => linha.Reposicionar(posicao));
    }

    IReadOnlyList<ChaveLocal> IProdutoPublicado.ChavesDasBancasQuePublicam => [.. BancasQuePublicam.Select(static banca => banca.Chave)];

    void IProdutoPublicado.AtualizarBancasQuePublicam(IReadOnlyList<ChaveLocal> chaves) => DefinirBancasQuePublicam(chaves);

    internal void ResolverBancas(BancasDoProcessoPorChave bancas)
    {
        BancaResponsavelId = bancas.IdDa(BancaResponsavelChave);
        foreach (BancaDaPublicacaoDaFase banca in _bancasQuePublicam)
        {
            banca.ResolverBanca(bancas.IdDa(banca.Chave.Valor));
        }
    }

    internal void VincularFase(Guid faseCronogramaId) => FaseCronogramaId = faseCronogramaId;

    /// <summary>
    /// Retarget do papel na instância <b>rastreada</b>, usado pela reconciliação por
    /// <see cref="AtoCodigo"/> (<see cref="Services.ProdutosPublicados"/>) que
    /// <see cref="FaseCronograma.AtualizarDe"/> aplica — ver o <c>&lt;remarks&gt;</c> de lá sobre
    /// por que o índice único proíbe recriar a linha.
    /// </summary>
    void IProdutoPublicado.AtualizarPapel(PapelDaPublicacaoPrevista? papel) => Papel = papel;
}
