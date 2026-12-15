namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Enums;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um produto que uma <see cref="EtapaProcesso"/> publica (0..*): o código do tipo de ato e
/// o papel daquela publicação no ciclo recursal da etapa.
/// </summary>
/// <remarks>
/// <para>
/// Gêmeo de <see cref="ProdutoDaFase"/> num nível abaixo. Existe porque o certame publica
/// por etapa, não só por fase: a prova objetiva divulga o gabarito e, depois, o resultado
/// da própria prova — dois ciclos independentes dentro da mesma fase de avaliação, que um
/// produto pendurado na fase não distingue.
/// </para>
/// <para>
/// <b>Declara intenção, nunca estado</b>, pelo mesmo motivo do produto da fase: o produto
/// diz o que a etapa publicará, e o ato efetivamente publicado é dado, registrado em
/// Publicações.
/// </para>
/// </remarks>
public sealed class ProdutoDaEtapa : EntityBase, IProdutoPublicado
{
    public Guid EtapaProcessoId { get; private set; }

    /// <summary>Código do tipo de ato publicado — chave natural dentro da etapa.</summary>
    public string AtoCodigo { get; private set; } = string.Empty;

    /// <summary>
    /// O papel da publicação no ciclo recursal da etapa, ou <see langword="null"/> quando o
    /// ato não é resultado — a etapa publica um aviso sem por isso produzir resultado.
    /// </summary>
    public PapelDaPublicacaoPrevista? Papel { get; private set; }

    /// <summary>Chave local da banca responsável, quando indicada.</summary>
    public string? BancaResponsavelChave { get; private set; }

    /// <summary>
    /// Identidade da banca que a chave cita, quando ela existe no processo. É sempre derivada da chave pelo processo
    /// (<see cref="ResolverBancas"/>): nunca vem do cliente nem sai no documento de troca.
    /// </summary>
    public Guid? BancaResponsavelId { get; private set; }

    private readonly ListaDasBancasQuePublicam<BancaDaPublicacaoDaEtapa> _bancasQuePublicam = [];

    /// <summary>As bancas que publicam esta publicação prevista, na ordem da lista. Lista vazia e lista omitida valem o mesmo.</summary>
    public IReadOnlyList<BancaDaPublicacaoDaEtapa> BancasQuePublicam => [.. _bancasQuePublicam.OrderBy(static banca => banca.Posicao)];

    private ProdutoDaEtapa() { }

    /// <summary>
    /// Cria o produto. Que o tipo de ato exista, esteja vigente e seja resultado no catálogo
    /// é I/O — resolvido em Application (ADR-0042).
    /// </summary>
    public static ProdutoDaEtapa Criar(string atoCodigo, PapelDaPublicacaoPrevista? papel, string? bancaResponsavelChave = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(atoCodigo);

        return new ProdutoDaEtapa
        {
            AtoCodigo = atoCodigo,
            Papel = papel,
            BancaResponsavelChave = bancaResponsavelChave,
        };
    }

    /// <summary>Reidrata o produto preservando o <see cref="EntityBase.Id"/> congelado.</summary>
    public static ProdutoDaEtapa Reidratar(Guid id, string atoCodigo, PapelDaPublicacaoPrevista? papel, BancasCongeladasDaPublicacaoPrevista? bancas = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(atoCodigo);
        if (id == Guid.Empty)
        {
            throw new ArgumentException("O produto reidratado deve declarar o Id congelado no envelope.", nameof(id));
        }

        BancasCongeladasDaPublicacaoPrevista congeladas = (bancas ?? BancasCongeladasDaPublicacaoPrevista.Nenhuma).Conferida();
        ProdutoDaEtapa produto = new() { Id = id, AtoCodigo = atoCodigo, Papel = papel };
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
            BancaDaPublicacaoDaEtapa banca = BancaDaPublicacaoDaEtapa.Criar(Id, congeladas[indice].Chave, indice + 1);
            banca.ResolverBanca(congeladas[indice].Id);
            _bancasQuePublicam.Add(banca);
        }
    }

    /// <summary>
    /// Troca o papel preservando a linha. A reconciliação (<see cref="Services.ProdutosPublicados"/>) casa o produto vivo
    /// pelo ato quando o papel foi o que mudou; recriá-lo faria a mesma matéria sair e voltar,
    /// com DELETE e INSERT disputando o mesmo slot do índice único na mesma transação.
    /// </summary>
    void IProdutoPublicado.AtualizarPapel(PapelDaPublicacaoPrevista? papel) => Papel = papel;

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
            (chave, posicao) => BancaDaPublicacaoDaEtapa.Criar(Id, chave, posicao),
            static (linha, posicao) => linha.Reposicionar(posicao));
    }

    IReadOnlyList<ChaveLocal> IProdutoPublicado.ChavesDasBancasQuePublicam => [.. BancasQuePublicam.Select(static banca => banca.Chave)];

    void IProdutoPublicado.AtualizarBancasQuePublicam(IReadOnlyList<ChaveLocal> chaves) => DefinirBancasQuePublicam(chaves);

    internal void ResolverBancas(BancasDoProcessoPorChave bancas)
    {
        BancaResponsavelId = bancas.IdDa(BancaResponsavelChave);
        foreach (BancaDaPublicacaoDaEtapa banca in _bancasQuePublicam)
        {
            banca.ResolverBanca(bancas.IdDa(banca.Chave.Valor));
        }
    }

    internal void VincularEtapa(Guid etapaProcessoId) => EtapaProcessoId = etapaProcessoId;
}
