namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using System.Diagnostics;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O julgamento, por uma banca, dos recursos de uma inscrição contra a mesma decisão (UNI-REQ-0273 a UNI-REQ-0278). Cada
/// proposta tem a própria votação. A situação do julgamento se calcula do que já foi registrado, e nada se altera depois.
/// </summary>
public sealed class JulgamentoDeRecurso : IForensicEntity
{
    private readonly List<RecursoDoJulgamento> _recursos = [];
    private readonly List<EncaminhamentoDoRecurso> _encaminhamentos = [];
    private readonly List<PropostaDoJulgamento> _propostas = [];

    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid ProcessoSeletivoId { get; private init; }
    public Guid InscricaoId { get; private init; }
    public Guid? TipoFaseOrigemId { get; private init; }
    public Guid? EtapaProcessoId { get; private init; }
    public TipoMotivoDeDecisao TipoDeDecisao { get; private init; }
    public TipoDeAlvoDoProcedimentoDeRecurso? TipoDoAlvo { get; private init; }
    public string? Alvo { get; private init; }
    public Guid? ChamadaId { get; private init; }
    public DateTimeOffset AbertoEm { get; private init; }

    /// <summary>O julgamento já decidido da mesma decisão contestada, ao qual este se segue; nulo no primeiro.</summary>
    public Guid? AnteriorId { get; private init; }

    /// <summary>A decisão que conclui o julgamento; nula enquanto ele está em curso.</summary>
    public DecisaoDeRecurso? Decisao { get; private set; }

    /// <summary>A decisão contestada, comparável pelo valor.</summary>
    public DecisaoContestada Contestada => DecisaoContestada.Reidratar(
        TipoFaseOrigemId, EtapaProcessoId, TipoDeDecisao, TipoDoAlvo, Alvo, ChamadaId);

    /// <summary>Se os votos e o resultado deste julgamento se gravam cifrados.</summary>
    public bool ResultadoExigeCifra => ProtecaoDoResultado.ExigeCifra(TipoDeDecisao);

    public IReadOnlyList<RecursoDoJulgamento> Recursos => _recursos.AsReadOnly();
    public IReadOnlyList<EncaminhamentoDoRecurso> Encaminhamentos => _encaminhamentos.AsReadOnly();
    public IReadOnlyList<PropostaDoJulgamento> Propostas => _propostas.AsReadOnly();

    public EncaminhamentoDoRecurso? EncaminhamentoAtual => _encaminhamentos.MaxBy(static encaminhamento => encaminhamento.Numero);

    /// <summary>
    /// A última proposta; nula quando não há proposta, quando ela foi devolvida ou quando o recurso foi encaminhado de novo
    /// depois dela.
    /// </summary>
    public PropostaDoJulgamento? PropostaAtual =>
        _propostas.MaxBy(static proposta => proposta.Numero) is { Devolucao: null } ultima && ultima.EncaminhamentoId == EncaminhamentoAtual?.Id
            ? ultima
            : null;

    /// <summary>O fim do prazo de recurso; com vários recursos no julgamento, o que termina por último.</summary>
    /// <param name="prazoDasDecisoes">O prazo de cada decisão recorrida, pelo identificador dela.</param>
    public DateTimeOffset FimDoPrazo(IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida> prazoDasDecisoes)
    {
        ArgumentNullException.ThrowIfNull(prazoDasDecisoes);
        return _recursos.Max(recurso => prazoDasDecisoes[recurso.DecisaoRecorridaId].FimExclusivo);
    }

    /// <summary>
    /// A situação no instante informado. O fim do prazo é exclusivo: no próprio instante dele o prazo já terminou.
    /// </summary>
    /// <param name="fimDoPrazo">O maior fim de prazo entre os recursos que o julgamento reúne.</param>
    /// <param name="instante">O momento da consulta.</param>
    public SituacaoDoJulgamento SituacaoEm(DateTimeOffset fimDoPrazo, DateTimeOffset instante)
    {
        if (Decisao is not null) { return SituacaoDoJulgamento.Decidido; }
        return instante < fimDoPrazo ? SituacaoDoJulgamento.AguardandoFimDoPrazo : SituacaoDoJulgamento.ProntoParaJulgar;
    }

    private JulgamentoDeRecurso() { }

    private JulgamentoDeRecurso(DecisaoContestada contestada)
    {
        TipoFaseOrigemId = contestada.Lugar.TipoFaseOrigemId;
        EtapaProcessoId = contestada.Lugar.EtapaProcessoId;
        TipoDeDecisao = contestada.TipoDeDecisao;
        TipoDoAlvo = contestada.Alvo?.Tipo;
        Alvo = contestada.Alvo?.Valor;
        ChamadaId = contestada.ChamadaId;
    }

    public static JulgamentoDeRecurso Abrir(Guid processoSeletivoId, Guid inscricaoId, DecisaoContestada contestada, DateTimeOffset instante)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(processoSeletivoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(inscricaoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(contestada);
        return new(contestada)
        {
            ProcessoSeletivoId = processoSeletivoId,
            InscricaoId = inscricaoId,
            AbertoEm = JanelaDeTempo.EmUtc(instante)!.Value,
        };
    }

    /// <summary>Abre o julgamento dos recursos que chegam depois de este ter sido decidido.</summary>
    public JulgamentoDeRecurso AbrirSeguinte(DateTimeOffset instante)
    {
        if (Decisao is null) { throw new InvalidOperationException("O julgamento ainda não foi decidido e continua recebendo recursos."); }
        return new(Contestada)
        {
            ProcessoSeletivoId = ProcessoSeletivoId,
            InscricaoId = InscricaoId,
            AbertoEm = JanelaDeTempo.EmUtc(instante)!.Value,
            AnteriorId = Id,
        };
    }

    /// <summary>Reúne ao julgamento mais uma decisão recorrida. A que já foi recebida não se repete.</summary>
    /// <exception cref="ArgumentException">A decisão recorrida é de outro processo, de outra inscrição ou de outra decisão.</exception>
    public void Receber(DecisaoContestadaNoRecurso recorrida)
    {
        ArgumentNullException.ThrowIfNull(recorrida);
        if (Decisao is not null) { throw new InvalidOperationException("O julgamento já foi decidido e não recebe outro recurso."); }
        if (!EhDesteJulgamento(recorrida)) { throw new ArgumentException("A decisão recorrida não é a que este julgamento reúne.", nameof(recorrida)); }
        if (_recursos.Exists(recurso => recurso.DecisaoRecorridaId == recorrida.Id)) { return; }
        _recursos.Add(RecursoDoJulgamento.Criar(Id, recorrida));
    }

    /// <summary>
    /// Encaminha a uma banca. Com a mesma banca e a mesma versão, devolve o encaminhamento que já vale, salvo se ele já tem
    /// proposta: o encaminhamento novo a deixa para trás, com os votos, e a banca julga de novo com todos os recursos reunidos.
    /// </summary>
    public Result<EncaminhamentoDoRecurso> Encaminhar(Guid bancaId, Guid versaoRegenteId, AutoriaDoRegistro? autoria, DateTimeOffset instante)
    {
        if (Decisao is not null) { return Result<EncaminhamentoDoRecurso>.Failure(JulgamentoDeRecursoErrors.JulgamentoConcluido()); }
        if (EncaminhamentoAtual is { } atual && atual.BancaId == bancaId && atual.VersaoRegenteId == versaoRegenteId && !TemProposta(atual))
        {
            return Result<EncaminhamentoDoRecurso>.Success(atual);
        }

        EncaminhamentoDoRecurso novo = EncaminhamentoDoRecurso.Criar(this, bancaId, versaoRegenteId, _encaminhamentos.Count + 1, autoria, instante);
        _encaminhamentos.Add(novo);
        return Result<EncaminhamentoDoRecurso>.Success(novo);
    }

    /// <summary>
    /// Registra a proposta que a banca vai votar. A nova substitui a anterior, cujos votos não valem para ela. A banca incompleta
    /// já propõe: a composição se cobra de quem vota e de quem encerra a votação.
    /// Na matéria que decide a situação da pessoa, a proposta melhora o resultado mesmo sem correção de nota.
    /// </summary>
    public Result<PropostaDoJulgamento> Propor(AtuacaoNoJulgamento atuacao, bool correcaoMelhora)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        List<FieldError> recusas = [.. atuacao.RecusasDoImpedimentoEDoPrazo(), .. RecusasDaConclusao(), .. RecusasDaPropostaNova()];
        if (recusas.Count > 0) { return Result<PropostaDoJulgamento>.ValidationFailure(recusas); }
        bool itemMelhora = MelhoraPelaSituacao.Basta(TipoDeDecisao) || correcaoMelhora;
        PropostaDoJulgamento proposta = PropostaDoJulgamento.Criar(Id, EncaminhamentoAtual!.Id, _propostas.Count + 1, itemMelhora,
            new(atuacao.Pessoa.ContaId, atuacao.Pessoa.Nome, atuacao.Instante));
        _propostas.Add(proposta);
        return Result<PropostaDoJulgamento>.Success(proposta);
    }

    /// <summary>
    /// Registra o voto da pessoa pelo lugar que ela ocupa. No encerramento por todos os titulares, o último voto esperado
    /// encerra a votação.
    /// </summary>
    public Result<VotoDoJulgamento> Votar(AtuacaoNoJulgamento atuacao, Guid propostaId, SentidoDoMotivo? sentido)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        List<FieldError> recusas = RecusasDoVoto(atuacao, propostaId, sentido);
        if (recusas.Count > 0) { return Result<VotoDoJulgamento>.ValidationFailure(recusas); }
        PropostaDoJulgamento proposta = PropostaAtual!;
        VotosDoJulgamento votos = proposta.VotosRegistrados;
        VotoDoJulgamento voto = votos.Registrar(votos.LugarDe(atuacao)!, atuacao.Pessoa, sentido!.Value, atuacao.Instante);
        EncerrarComOUltimoVoto(proposta, atuacao);
        return Result<VotoDoJulgamento>.Success(voto);
    }

    public Result<VotacaoDoJulgamento> Encerrar(AtuacaoNoJulgamento atuacao, Guid propostaId)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        ResultadoDaContagem? contagem = PropostaEmVotacao(propostaId)?.VotosRegistrados.Contar(atuacao);
        List<FieldError> recusas =
        [
            .. atuacao.RecusasDoImpedimentoEDoPrazo(),
            .. atuacao.RecusasDaBancaIncompleta(),
            .. RecusasDaConclusao(),
            .. RecusasDaProposta(propostaId),
            .. RecusasDaVotacaoEncerrada(propostaId),
            .. RecusasDaContagem(contagem),
        ];
        return recusas.Count == 0 && contagem is SentidoApurado apurado
            ? Result<VotacaoDoJulgamento>.Success(PropostaAtual!.Encerrar(atuacao, apurado.Sentido, atuacao.Pessoa))
            : Result<VotacaoDoJulgamento>.ValidationFailure(recusas);
    }

    /// <summary>
    /// A participação da pessoa na votação da proposta atual. Pode votar quem não teria recusado um voto de sentido diferente do
    /// que já deu.
    /// </summary>
    public ParticipacaoNaVotacao ParticipacaoDe(AtuacaoNoJulgamento atuacao)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        Guid propostaId = PropostaAtual?.Id ?? Guid.Empty;
        VotoDoJulgamento? voto = PropostaAtual?.VotosRegistrados.Da(atuacao.Pessoa);
        SentidoDoMotivo aindaNaoDado = voto?.Sentido == SentidoDoMotivo.Favoravel ? SentidoDoMotivo.Desfavoravel : SentidoDoMotivo.Favoravel;
        return new(
            LugarDeQuemVota(atuacao, propostaId)?.FuncaoDoVoto ?? voto?.FuncaoDoVoto,
            voto?.Sentido,
            PodeVotar: RecusasDoVoto(atuacao, propostaId, aindaNaoDado).Count == 0);
    }

    /// <summary>Os votos registrados e os que faltam na proposta atual, por função; vazio quando não há proposta.</summary>
    public IReadOnlyList<VotosDaFuncao> VotosPorFuncao(AtuacaoNoJulgamento atuacao)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        return PropostaAtual is { } atual ? atual.VotosRegistrados.PorFuncao(atuacao, aberta: atual.Votacao is null) : [];
    }

    /// <summary>Entre os motivos que o processo escolheu, os que servem para decidir este julgamento.</summary>
    internal IEnumerable<MotivoDeDecisaoDoProcesso> MotivosAceitos(IReadOnlyList<MotivoDeDecisaoDoProcesso> motivos) =>
        motivos.Where(motivo => motivo.Tipo == Contestada.TipoDeDecisao && motivo.Lugar == Contestada.Lugar);

    /// <summary>As recusas de devolver, para que só se cifre a justificativa de um pedido válido.</summary>
    internal IReadOnlyList<FieldError> ConferirDevolucao(AtuacaoNoJulgamento atuacao, Guid propostaId, string? justificativa)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        return
        [
            .. atuacao.RecusasDoImpedimentoEDoPrazo(),
            .. RecusasDaConclusao(),
            .. RecusasDaProposta(propostaId),
            .. PropostaInformada(propostaId) is { FavoravelSemMelhora: true } ? [] : RecusasDaVotacaoEncerrada(propostaId),
            .. JustificativaDoJulgamento.Recusas(justificativa),
        ];
    }

    /// <summary>Devolve a proposta. O julgamento fica sem proposta até que se registre outra, com votação própria.</summary>
    public Result<DevolucaoDaProposta> Devolver(AtuacaoNoJulgamento atuacao, Guid propostaId, string? justificativa, TextoSensivelCifrado cifrada)
    {
        IReadOnlyList<FieldError> recusas = ConferirDevolucao(atuacao, propostaId, justificativa);
        return recusas.Count == 0
            ? Result<DevolucaoDaProposta>.Success(PropostaAtual!.Devolver(cifrada, atuacao.Pessoa, atuacao.Instante))
            : Result<DevolucaoDaProposta>.ValidationFailure(recusas);
    }

    /// <summary>As recusas de decidir, para que só se cifre a justificativa de um pedido válido.</summary>
    /// <param name="atuacao">A pessoa que decide, no instante do ato.</param>
    /// <param name="pedido">A proposta, o motivo e a justificativa informados.</param>
    /// <param name="motivos">Os motivos que o processo escolheu na versão que rege o julgamento.</param>
    internal IReadOnlyList<FieldError> ConferirDecisao(
        AtuacaoNoJulgamento atuacao, PedidoDeDecisao pedido, IReadOnlyList<MotivoDeDecisaoDoProcesso> motivos)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(motivos);
        return
        [
            .. atuacao.RecusasDoImpedimentoEDoPrazo(),
            .. RecusasDaConclusao(),
            .. RecusasDaProposta(pedido.PropostaId),
            .. RecusasDoResultado(PropostaInformada(pedido.PropostaId)),
            .. RecusasDoMotivo(pedido, motivos),
            .. JustificativaDoJulgamento.Recusas(pedido.Justificativa),
        ];
    }

    /// <summary>Decide o recurso no sentido apurado e conclui o julgamento.</summary>
    public Result<DecisaoDeRecurso> Decidir(AtuacaoNoJulgamento atuacao, PedidoDeDecisao pedido,
        IReadOnlyList<MotivoDeDecisaoDoProcesso> motivos, TextoSensivelCifrado cifrada)
    {
        IReadOnlyList<FieldError> recusas = ConferirDecisao(atuacao, pedido, motivos);
        if (recusas.Count > 0) { return Result<DecisaoDeRecurso>.ValidationFailure(recusas); }
        Decisao = DecisaoDeRecurso.Criar(
            Id, PropostaAtual!.Votacao!, pedido.MotivoId!.Value, cifrada, atuacao.Pessoa, atuacao.Instante);
        return Result<DecisaoDeRecurso>.Success(Decisao);
    }

    private bool TemProposta(EncaminhamentoDoRecurso encaminhamento) =>
        _propostas.Exists(proposta => proposta.EncaminhamentoId == encaminhamento.Id);

    private bool EhDesteJulgamento(DecisaoContestadaNoRecurso recorrida) =>
        recorrida.ProcessoSeletivoId == ProcessoSeletivoId && recorrida.InscricaoId == InscricaoId && recorrida.Decisao == Contestada;

    private static void EncerrarComOUltimoVoto(PropostaDoJulgamento proposta, AtuacaoNoJulgamento atuacao)
    {
        if (atuacao.Regra.Encerramento == EncerramentoDaVotacao.TodosOsTitulares &&
            proposta.VotosRegistrados.Contar(atuacao) is SentidoApurado apurado)
        {
            proposta.Encerrar(atuacao, apurado.Sentido, encerradaPor: null);
        }
    }

    private List<FieldError> RecusasDoVoto(AtuacaoNoJulgamento atuacao, Guid propostaId, SentidoDoMotivo? sentido) =>
    [
        .. RecusasDoSentido(sentido),
        .. atuacao.RecusasDoImpedimentoEDoPrazo(),
        .. atuacao.RecusasDaBancaIncompleta(),
        .. RecusasSemLugar(LugarDeQuemVota(atuacao, propostaId)),
        .. RecusasDaConclusao(),
        .. RecusasDaProposta(propostaId),
        .. RecusasDaVotacaoEncerrada(propostaId),
        .. RecusasDoLugar(atuacao, propostaId, sentido),
    ];

    private static IEnumerable<FieldError> RecusasDoSentido(SentidoDoMotivo? sentido)
    {
        if (sentido is not { } informado || !Enum.IsDefined(informado)) { yield return new("sentido", JulgamentoDeRecursoErrors.SentidoInvalido()); }
    }

    private static IEnumerable<FieldError> RecusasSemLugar(LugarDeVoto? lugar)
    {
        if (lugar is null) { yield return new(null, JulgamentoDeRecursoErrors.SemLugarNaVotacao()); }
    }

    private IEnumerable<FieldError> RecusasDaConclusao()
    {
        if (Decisao is not null) { yield return new(null, JulgamentoDeRecursoErrors.JulgamentoConcluido()); }
    }

    private IEnumerable<FieldError> RecusasDaPropostaNova()
    {
        if (EncaminhamentoAtual is null) { yield return new(null, JulgamentoDeRecursoErrors.SemEncaminhamento()); }
        else if (PropostaAtual?.Votacao is not null) { yield return new(null, JulgamentoDeRecursoErrors.VotacaoEncerrada()); }
    }

    private IEnumerable<FieldError> RecusasDaProposta(Guid propostaId)
    {
        if (PropostaAtual is not { } atual) { yield return new(null, JulgamentoDeRecursoErrors.VotoSemProposta()); }
        else if (atual.Id != propostaId) { yield return new(null, JulgamentoDeRecursoErrors.PropostaMudou()); }
    }

    private IEnumerable<FieldError> RecusasDaVotacaoEncerrada(Guid propostaId)
    {
        if (PropostaInformada(propostaId)?.Votacao is not null) { yield return new(null, JulgamentoDeRecursoErrors.VotacaoEncerrada()); }
    }

    private static IEnumerable<FieldError> RecusasDoResultado(PropostaDoJulgamento? proposta)
    {
        if (proposta is { Votacao: null }) { yield return new(null, JulgamentoDeRecursoErrors.VotacaoEmCurso()); }
        else if (proposta is { FavoravelSemMelhora: true }) { yield return new(null, JulgamentoDeRecursoErrors.DeferimentoSemMelhora()); }
    }

    private IEnumerable<FieldError> RecusasDoMotivo(PedidoDeDecisao pedido, IReadOnlyList<MotivoDeDecisaoDoProcesso> motivos)
    {
        if (pedido.MotivoId is not { } motivoId || motivoId == Guid.Empty)
        {
            yield return new("motivoId", JulgamentoDeRecursoErrors.MotivoNaoInformado());
        }
        else if (MotivosAceitos(motivos).FirstOrDefault(motivo => motivo.MotivoDeDecisaoOrigemId == motivoId) is not { } escolhido)
        {
            yield return new("motivoId", JulgamentoDeRecursoErrors.MotivoNaoAceito());
        }
        else if (PropostaInformada(pedido.PropostaId)?.Votacao is { } votacao && votacao.SentidoApurado != escolhido.Sentido)
        {
            yield return new("motivoId", JulgamentoDeRecursoErrors.MotivoIncoerente());
        }
    }

    /// <summary>O lugar depende dos votos já dados na proposta; sem a proposta informada, é o da composição da banca.</summary>
    private LugarDeVoto? LugarDeQuemVota(AtuacaoNoJulgamento atuacao, Guid propostaId) =>
        PropostaInformada(propostaId) is { } atual ? atual.VotosRegistrados.LugarDe(atuacao) : atuacao.Lugar;

    private IEnumerable<FieldError> RecusasDoLugar(AtuacaoNoJulgamento atuacao, Guid propostaId, SentidoDoMotivo? sentido) =>
        PropostaInformada(propostaId)?.VotosRegistrados is { } votos && votos.LugarDe(atuacao) is { } lugar
            ? votos.RecusasDoLugar(lugar, atuacao.Pessoa, sentido)
            : [];

    private static IEnumerable<FieldError> RecusasDaContagem(ResultadoDaContagem? contagem) => contagem switch
    {
        FaltamVotos faltam => [new(null, JulgamentoDeRecursoErrors.QuorumNaoAtingido(faltam.Quantidade))],
        FaltaVotoDaPresidencia => [new(null, JulgamentoDeRecursoErrors.PresidenteSemVoto())],
        ExigeNovaVotacao => [new(null, JulgamentoDeRecursoErrors.VotacaoSemMaioria())],
        SentidoApurado or null => [],
        _ => throw new UnreachableException($"Resultado da contagem sem tratamento: {contagem.GetType().Name}."),
    };

    private PropostaDoJulgamento? PropostaEmVotacao(Guid propostaId) =>
        PropostaInformada(propostaId) is { Votacao: null } proposta ? proposta : null;

    /// <summary>A proposta atual, quando é a informada; nula quando não é, ou quando não há proposta atual.</summary>
    private PropostaDoJulgamento? PropostaInformada(Guid propostaId) => PropostaAtual is { } atual && atual.Id == propostaId ? atual : null;
}
