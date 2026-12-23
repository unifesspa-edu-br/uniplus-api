namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A conclusão da pré-análise de um cadastro: a conferência, o parecer preliminar e os pedidos de reenvio que chegam à
/// pessoa. Só recebe inclusão.
/// </summary>
public sealed class ConclusaoDaPreAnalise : IForensicEntity
{
    private readonly List<PedidoDeReenvio> _pedidos = [];
    private readonly List<DocumentoDaPreAnalise> _documentos = [];
    private List<Guid> _comprovantesConferidos = [];

    public Guid Id { get; private init; }
    public Guid AvaliacaoId { get; private init; }

    /// <summary>A atribuição pela qual quem assina tinha o cadastro.</summary>
    public Guid AtribuicaoId { get; private init; }

    public Guid DesignacaoId { get; private init; }

    /// <summary>A ordem entre as conclusões da mesma avaliação, começando em 1.</summary>
    public int Numero { get; private init; }

    public string RegistradaPorEmissor { get; private init; } = null!;
    public string RegistradaPorContaId { get; private init; } = null!;
    public DateTimeOffset ConcluidaEm { get; private init; }

    /// <summary>Os envios da pessoa que estavam à vista de quem concluiu.</summary>
    public IReadOnlyList<Guid> ComprovantesConferidos => _comprovantesConferidos;

    public ConteudoCifradoDasMarcacoes Marcacoes { get; private init; } = null!;

    public ConteudoCifradoDoParecer? ParecerPreliminar { get; private init; }

    public IReadOnlyCollection<PedidoDeReenvio> Pedidos => _pedidos.AsReadOnly();

    /// <summary>Os documentos que quem concluiu podia abrir.</summary>
    public IReadOnlyCollection<DocumentoDaPreAnalise> Documentos => _documentos.AsReadOnly();

    private ConclusaoDaPreAnalise() { }

    public static ConclusaoDaPreAnalise Registrar(AvaliacaoDaConvocacao avaliacao, PessoaDaBanca quemAvalia,
        ConclusaoCifrada cifrada, IReadOnlyCollection<Guid> comprovantes, int numero, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentNullException.ThrowIfNull(quemAvalia);
        ArgumentNullException.ThrowIfNull(cifrada);
        ArgumentNullException.ThrowIfNull(comprovantes);
        ArgumentOutOfRangeException.ThrowIfEqual(cifrada.Id, Guid.Empty, nameof(cifrada));
        ArgumentOutOfRangeException.ThrowIfEqual(instante, default);
        ArgumentOutOfRangeException.ThrowIfZero(comprovantes.Count, nameof(comprovantes));
        ConclusaoDaPreAnalise conclusao = Assinada(avaliacao, quemAvalia, cifrada, comprovantes, instante, numero);
        conclusao._pedidos.AddRange(cifrada.Pedidos.Select(pedido => PedidoDeReenvio.Do(conclusao.Id, pedido)));
        conclusao._documentos.AddRange(cifrada.Documentos.Select(documento => DocumentoDaPreAnalise.Do(conclusao.Id, documento)));
        return conclusao;
    }

    private static ConclusaoDaPreAnalise Assinada(AvaliacaoDaConvocacao avaliacao, PessoaDaBanca quemAvalia,
        ConclusaoCifrada cifrada, IReadOnlyCollection<Guid> comprovantes, DateTimeOffset instante, int numero) => new()
        {
            Id = cifrada.Id,
            AvaliacaoId = avaliacao.Id,
            AtribuicaoId = avaliacao.AtribuicaoVigenteId ?? throw SemAtribuicao(),
            DesignacaoId = avaliacao.DesignacaoId ?? throw SemAtribuicao(),
            Numero = numero,
            RegistradaPorEmissor = quemAvalia.Emissor,
            RegistradaPorContaId = quemAvalia.ContaId,
            ConcluidaEm = JanelaDeTempo.EmUtc(instante)!.Value,
            _comprovantesConferidos = [.. comprovantes.Order()],
            Marcacoes = cifrada.Marcacoes,
            ParecerPreliminar = cifrada.ParecerPreliminar,
        };

    private static InvalidOperationException SemAtribuicao() => new("A conclusão exige que o cadastro esteja com uma pessoa avaliadora.");
}
