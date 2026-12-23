namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O resultado que se propõe para o recurso, com os votos dados a ele e o encerramento da votação.</summary>
public sealed class PropostaDoJulgamento : IForensicEntity
{
    private readonly List<VotoDoJulgamento> _votos = [];
    private readonly List<NotaDaProposta> _notas = [];
    private bool? _itemMelhora;

    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid JulgamentoId { get; private init; }
    public Guid EncaminhamentoId { get; private init; }

    /// <summary>A posição entre as propostas do julgamento, a partir de 1.</summary>
    public int Numero { get; private init; }

    /// <summary>Se a proposta melhora o que a pessoa contestou, quando a linha o guarda em claro.</summary>
    public bool? ItemMelhoraEmClaro { get; private set; }

    public byte[]? ResultadoCifrado { get; private set; }

    /// <summary>Prende o conteúdo cifrado a este registro.</summary>
    public byte[]? ResultadoHmac { get; private set; }

    /// <summary>
    /// Se a proposta melhora o que a pessoa contestou. Também se protege: a proposta que não melhora e tem decisão só pode ter
    /// sido indeferida.
    /// </summary>
    /// <exception cref="InvalidOperationException">A proposta foi lida do banco sem decifrar o resultado.</exception>
    public bool ItemMelhora =>
        _itemMelhora ?? ItemMelhoraEmClaro ?? throw new InvalidOperationException($"O resultado da proposta {Id} não foi decifrado.");

    public string RegistradaPor { get; private init; } = null!;
    public string? RegistradaPorNome { get; private init; }
    public DateTimeOffset RegistradaEm { get; private init; }

    /// <summary>As notas do ENEM que a proposta corrige; vazia quando não corrige nota.</summary>
    public IReadOnlyList<NotaDaProposta> Notas => _notas.AsReadOnly();

    /// <summary>Todos os registros de voto, inclusive os que já não contam.</summary>
    public IReadOnlyList<VotoDoJulgamento> Votos => _votos.AsReadOnly();

    /// <summary>O encerramento da votação; nulo enquanto ela está em curso.</summary>
    public VotacaoDoJulgamento? Votacao { get; private set; }

    /// <summary>A devolução da proposta; nula enquanto ela não é devolvida.</summary>
    public DevolucaoDaProposta? Devolucao { get; private set; }

    /// <summary>
    /// Se a votação foi favorável sem que a proposta melhore o que a pessoa contestou. Não há o que deferir, e resta devolver a
    /// proposta.
    /// </summary>
    public bool FavoravelSemMelhora => !ItemMelhora && Votacao is { SentidoApurado: SentidoDoMotivo.Favoravel };

    private PropostaDoJulgamento() { }

    public static PropostaDoJulgamento Criar(Guid julgamentoId, Guid encaminhamentoId, int numero, PedidoDeProposta pedido,
        PessoaDaBanca registradaPor, DateTimeOffset instante)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(julgamentoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(encaminhamentoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(registradaPor);
        return new(pedido, registradaPor)
        {
            JulgamentoId = julgamentoId,
            EncaminhamentoId = encaminhamentoId,
            Numero = numero,
            RegistradaEm = JanelaDeTempo.EmUtc(instante)!.Value,
        };
    }

    private PropostaDoJulgamento(PedidoDeProposta pedido, PessoaDaBanca registradaPor)
    {
        _itemMelhora = pedido.ItemMelhora;
        RegistradaPor = registradaPor.ContaId;
        RegistradaPorNome = registradaPor.Nome;
        _notas.AddRange(pedido.Notas.Select(NotaCorrigida));
    }

    private NotaDaProposta NotaCorrigida(NotaInformadaNaProposta informada) => NotaDaProposta.Criar(Id,
        EdicaoDoEnemDaNota.De(informada.EdicaoCodigo!), new(informada.AreaCodigo!, informada.Nota!.Value, informada.Situacao!.Value));

    internal VotosDoJulgamento VotosRegistrados => new(Id, _votos);

    internal VotacaoDoJulgamento Encerrar(AtuacaoNoJulgamento atuacao, SentidoDoMotivo sentidoApurado, PessoaDaBanca? encerradaPor)
    {
        if (Votacao is not null) { throw new InvalidOperationException("A votação da proposta já foi encerrada."); }
        IReadOnlyList<VotoDoJulgamento> votos = VotosRegistrados.QueContam;
        int favoraveis = votos.Count(static voto => voto.Sentido == SentidoDoMotivo.Favoravel);
        Votacao = VotacaoDoJulgamento.Criar(Id, sentidoApurado, favoraveis, votos.Count - favoraveis,
            atuacao.Integrantes - votos.Count, encerradaPor, atuacao.Instante);
        return Votacao;
    }

    internal DevolucaoDaProposta Devolver(TextoSensivelCifrado justificativa, PessoaDaBanca devolvidaPor, DateTimeOffset instante)
    {
        if (Devolucao is not null) { throw new InvalidOperationException("A proposta já foi devolvida."); }
        Devolucao = DevolucaoDaProposta.Criar(Id, justificativa, devolvidaPor, instante);
        return Devolucao;
    }

    /// <summary>Prepara a gravação em claro; só o repositório, ao gravar, chama.</summary>
    internal void GuardarEmClaro()
    {
        ItemMelhoraEmClaro = ItemMelhora;
        (ResultadoCifrado, ResultadoHmac) = (null, null);
    }

    /// <summary>Prepara a gravação cifrada; só o repositório, ao gravar, chama.</summary>
    internal void GuardarCifrado(byte[] cifrado, byte[] hmac)
    {
        ArgumentNullException.ThrowIfNull(cifrado);
        ArgumentNullException.ThrowIfNull(hmac);
        _itemMelhora = ItemMelhora;
        ItemMelhoraEmClaro = null;
        (ResultadoCifrado, ResultadoHmac) = (cifrado, hmac);
    }

    /// <summary>Devolve o resultado decifrado; só o repositório, ao ler, chama.</summary>
    internal void Restaurar(bool itemMelhora)
    {
        if (ResultadoCifrado is null) { throw new InvalidOperationException($"O resultado do registro {Id} não está cifrado."); }
        _itemMelhora = itemMelhora;
    }
}
