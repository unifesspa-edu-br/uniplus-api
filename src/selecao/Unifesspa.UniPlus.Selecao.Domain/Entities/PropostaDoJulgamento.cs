namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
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

    /// <summary>Se a proposta melhora, cifrado; nulo na proposta nova, até o repositório o cifrar.</summary>
    public byte[]? ResultadoCifrado { get; private set; }

    /// <summary>Prende o conteúdo cifrado a este registro.</summary>
    public byte[]? ResultadoHmac { get; private set; }

    /// <summary>
    /// Se a proposta melhora o que a pessoa contestou. Também se protege: a proposta que não melhora e tem decisão só pode ter
    /// sido indeferida.
    /// </summary>
    /// <exception cref="InvalidOperationException">A proposta foi lida do banco sem decifrar o resultado.</exception>
    public bool ItemMelhora =>
        _itemMelhora ?? throw new InvalidOperationException($"O resultado da proposta {Id} não foi decifrado.");

    public string RegistradaPor { get; private init; } = null!;
    public string? RegistradaPorNome { get; private init; }
    public DateTimeOffset RegistradaEm { get; private init; }

    /// <summary>Todos os registros de voto, inclusive os que já não contam.</summary>
    public IReadOnlyList<VotoDoJulgamento> Votos =>
        [.. _votos.OrderBy(static voto => voto.RegistradoEm).ThenBy(static voto => voto.OrdemDeRegistro == 0 ? long.MaxValue : voto.OrdemDeRegistro)];

    /// <summary>As notas informadas na proposta.</summary>
    public IReadOnlyList<NotaDaProposta> Notas => _notas.AsReadOnly();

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

    internal void GuardarNotas(IReadOnlyList<NotaInformadaNaProposta> notas) =>
        _notas.AddRange(notas.Select(n => NotaDaProposta.Criar(Id, n.EdicaoCodigo!, new AreaDaAvaliacao(n.AreaCodigo!, n.Nota!.Value, n.Situacao!.Value))));

    public static PropostaDoJulgamento Criar(Guid julgamentoId, Guid encaminhamentoId, int numero, bool itemMelhora, AutoriaDoRegistro autoria)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(julgamentoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(encaminhamentoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(autoria);
        return new()
        {
            JulgamentoId = julgamentoId,
            EncaminhamentoId = encaminhamentoId,
            Numero = numero,
            _itemMelhora = itemMelhora,
            RegistradaPor = autoria.RegistradoPor,
            RegistradaPorNome = autoria.RegistradoPorNome,
            RegistradaEm = JanelaDeTempo.EmUtc(autoria.RegistradoEm)!.Value,
        };
    }

    /// <summary>
    /// Registra o voto e, se a pessoa passou a votar por outro lugar, o registro que deixa livre o anterior. Devolve o do voto.
    /// </summary>
    internal VotoDoJulgamento Votar(AtuacaoNaVotacao atuacao, SentidoDoMotivo sentido)
    {
        _votos.AddRange(VotosDaVotacao.RegistrosDoVoto(Votos, atuacao, sentido).Select(novo => VotoDoJulgamento.Criar(Id, novo)));
        return _votos[^1];
    }

    /// <summary>Os votos que a votação desta proposta pede e já tem, sem dizer de quem são.</summary>
    internal AndamentoDaVotacao Andamento(RegraDeDeliberacao regra) => new(
        regra.Quorum!.Value, VotosDaVotacao.QueContam(_votos).Count, regra.Encerramento == EncerramentoDaVotacao.TodosOsTitulares, Votacao);

    internal VotacaoDoJulgamento Encerrar(AtuacaoNaVotacao atuacao, SentidoApurado apurado, PessoaDaBanca? encerradaPor)
    {
        if (Votacao is not null) { throw new InvalidOperationException("A votação da proposta já foi encerrada."); }
        List<SentidoDoMotivo> votos = [.. VotosDaVotacao.QueContam(_votos).Select(static voto => voto.Sentido!.Value)];
        Votacao = VotacaoDoJulgamento.Criar(Id, ApuracaoDaVotacao.De(apurado, votos),
            atuacao.Regra.Integrantes!.Value - votos.Count, encerradaPor, atuacao.Instante);
        return Votacao;
    }

    internal DevolucaoDaProposta Devolver(TextoSensivelCifrado justificativa, PessoaDaBanca devolvidaPor, DateTimeOffset instante)
    {
        if (Devolucao is not null) { throw new InvalidOperationException("A proposta já foi devolvida."); }
        Devolucao = DevolucaoDaProposta.Criar(Id, justificativa, devolvidaPor, instante);
        return Devolucao;
    }

    /// <summary>Guarda o resultado cifrado; só o repositório, ao gravar, chama.</summary>
    internal void GuardarCifrado(byte[] cifrado, byte[] hmac)
    {
        ArgumentNullException.ThrowIfNull(cifrado);
        ArgumentNullException.ThrowIfNull(hmac);
        (ResultadoCifrado, ResultadoHmac) = (cifrado, hmac);
    }

    /// <summary>Devolve o resultado decifrado; só o repositório, ao ler, chama.</summary>
    internal void Restaurar(bool itemMelhora)
    {
        if (ResultadoCifrado is null) { throw new InvalidOperationException($"O resultado do registro {Id} não está cifrado."); }
        _itemMelhora = itemMelhora;
    }
}
