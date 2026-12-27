namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O julgamento, por uma banca, dos recursos de uma inscrição contra a mesma decisão (UNI-REQ-0273 a UNI-REQ-0278). Na banca
/// que vota, cada proposta tem a própria votação; onde uma só pessoa decide, age quem está com o recurso, e a decisão segue a
/// proposta, sem voto. A situação do julgamento se calcula do que já foi registrado, e nada se altera depois.
/// </summary>
public sealed class JulgamentoDeRecurso : IForensicEntity
{
    private readonly List<RecursoDoJulgamento> _recursos = [];
    private readonly List<EncaminhamentoDoRecurso> _encaminhamentos = [];
    private readonly List<PropostaDoJulgamento> _propostas = [];
    private readonly List<AtribuicaoDoJulgamento> _atribuicoes = [];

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

    public IReadOnlyList<RecursoDoJulgamento> Recursos => _recursos.AsReadOnly();
    public IReadOnlyList<EncaminhamentoDoRecurso> Encaminhamentos => _encaminhamentos.AsReadOnly();
    public IReadOnlyList<PropostaDoJulgamento> Propostas => _propostas.AsReadOnly();
    public IReadOnlyList<AtribuicaoDoJulgamento> Atribuicoes => _atribuicoes.AsReadOnly();

    /// <summary>A atribuição que nenhuma outra sucedeu; nula enquanto o recurso está livre.</summary>
    public AtribuicaoDoJulgamento? AtribuicaoVigente =>
        _atribuicoes.Find(atribuicao => !_atribuicoes.Exists(outra => outra.AtribuicaoAnteriorId == atribuicao.Id));

    /// <summary>A devolução da proposta devolvida mais recente; nula quando nenhuma foi devolvida.</summary>
    public DevolucaoDaProposta? UltimaDevolucao =>
        _propostas.Where(proposta => proposta.Devolucao is not null && proposta.EncaminhamentoId == EncaminhamentoAtual?.Id)
            .MaxBy(static proposta => proposta.Numero)?.Devolucao;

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

    /// <summary>De que depende a banca começar: o prazo e o reexame de todos os recursos que o julgamento reúne.</summary>
    /// <param name="prazoDasDecisoes">O prazo de cada decisão recorrida, pelo identificador dela.</param>
    /// <param name="porConcluir">
    /// Quantos documentos o recurso de cada decisão recorrida tem por reexaminar; a decisão sem nenhum pode ficar de fora.
    /// </param>
    public InicioDoJulgamento InicioCom(
        IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida> prazoDasDecisoes, IReadOnlyDictionary<Guid, int> porConcluir) =>
        new(FimDoPrazo(prazoDasDecisoes), _recursos.Sum(recurso => porConcluir.GetValueOrDefault(recurso.DecisaoRecorridaId)));

    /// <summary>
    /// A situação no instante informado. O fim do prazo é exclusivo: no próprio instante dele o prazo já terminou.
    /// </summary>
    /// <param name="inicio">O prazo e o reexame dos recursos que o julgamento reúne.</param>
    /// <param name="instante">O momento da consulta.</param>
    public SituacaoDoJulgamento SituacaoEm(InicioDoJulgamento inicio, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(inicio);
        if (Decisao is { } decisao && decisao.DecididaEm <= instante) { return SituacaoDoJulgamento.Decidido; }
        if (instante < inicio.FimDoPrazo) { return SituacaoDoJulgamento.AguardandoFimDoPrazo; }
        return inicio.DocumentosPorConcluir > 0 ? SituacaoDoJulgamento.AguardandoReexame : SituacaoDoJulgamento.ProntoParaJulgar;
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
    public Result<EncaminhamentoDoRecurso> Encaminhar(Guid bancaId, Guid versaoRegenteId, DateTimeOffset instante)
    {
        if (Decisao is not null) { return Result<EncaminhamentoDoRecurso>.Failure(JulgamentoDeRecursoErrors.JulgamentoConcluido()); }
        if (EncaminhamentoAtual is { } atual && atual.BancaId == bancaId && atual.VersaoRegenteId == versaoRegenteId && !TemProposta(atual))
        {
            return Result<EncaminhamentoDoRecurso>.Success(atual);
        }

        EncaminhamentoDoRecurso novo = EncaminhamentoDoRecurso.Criar(this, bancaId, versaoRegenteId, _encaminhamentos.Count + 1, instante);
        _encaminhamentos.Add(novo);
        return Result<EncaminhamentoDoRecurso>.Success(novo);
    }

    /// <summary>Com quem está o recurso, visto por quem tem a designação informada; nula quando não está em exercício.</summary>
    internal SituacaoDaAtribuicaoDoRecurso SituacaoDaAtribuicaoPara(Guid? designacaoId)
    {
        if (AtribuicaoVigente is not { } vigente) { return SituacaoDaAtribuicaoDoRecurso.Livre; }
        return vigente.DesignacaoId == designacaoId
            ? SituacaoDaAtribuicaoDoRecurso.ComQuemConsulta
            : SituacaoDaAtribuicaoDoRecurso.ComOutraPessoa;
    }

    /// <summary>Se o recurso está com quem faz o pedido.</summary>
    internal bool EstaCom(AtuacaoNoJulgamento atuacao) => RecusasDaAtribuicaoDoRecurso.EstaCom(AtribuicaoVigente, atuacao);

    /// <summary>
    /// Onde uma só pessoa decide, quem está designado em exercício na banca toma para si o recurso livre, se o edital deixa o
    /// avaliador escolher.
    /// </summary>
    public Result<AtribuicaoDoJulgamento> Assumir(AtuacaoNoJulgamento atuacao)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        List<FieldError> recusas = RecusasDeQuemAssume(atuacao);
        if (recusas.Count > 0) { return Result<AtribuicaoDoJulgamento>.ValidationFailure(recusas); }
        Guid designacaoId = atuacao.DesignacaoDeQuemAtuaId
            ?? throw new InvalidOperationException("Quem assume o recurso precisa estar designado em exercício na banca.");
        bool porSubstituicao = RecusasDaAtribuicaoDoRecurso.SubstituiQuemEstaCom(AtribuicaoVigente, atuacao);
        return Incluir(AtribuicaoDoJulgamento.DeQuemAssume(
            this, designacaoId, atuacao.NaVotacao.Pessoa, porSubstituicao, atuacao.NaVotacao.Instante));
    }

    /// <summary>Se quem faz o pedido, designado em exercício na banca, pode assumir o recurso agora.</summary>
    internal bool PodeAssumir(AtuacaoNoJulgamento atuacao)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        return atuacao.DesignacaoDeQuemAtuaId is not null && RecusasDeQuemAssume(atuacao).Count == 0;
    }

    /// <summary>Se quem conduz a banca pode passar o recurso, como está agora, à designação informada.</summary>
    /// <remarks>Quem chama confere antes que a designação é desta banca, está em exercício e pode receber o recurso.</remarks>
    internal bool PodeSerAtribuidoA(AtuacaoNoJulgamento atuacao, DesignacaoNaBanca destino)
    {
        ArgumentNullException.ThrowIfNull(destino);
        return ConferirAtribuicao(atuacao, AtribuicaoVigente?.Id, destino).Count == 0;
    }

    /// <summary>As recusas de atribuir que dependem do julgamento, para que só se cifre a justificativa de um pedido válido.</summary>
    internal IReadOnlyList<FieldError> ConferirAtribuicao(AtuacaoNoJulgamento atuacao, Guid? vistaId, DesignacaoNaBanca? destino)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        return RecusasNaAtribuicao(atuacao, () =>
            [.. RecusasDaConclusao(), .. RecusasDaAtribuicaoDoRecurso.DeAtribuir(AtribuicaoVigente, vistaId, destino)]);
    }

    /// <summary>Quem conduz a banca passa o recurso, livre ou de outra pessoa, à designação escolhida.</summary>
    /// <remarks>Quem chama confere antes que a designação de destino é desta banca, está em exercício e pode receber o recurso.</remarks>
    public Result<AtribuicaoDoJulgamento> Atribuir(
        AtuacaoNoJulgamento atuacao, DesignacaoNaBanca destino, Guid? vistaId, TextoSensivelCifrado cifrada)
    {
        ArgumentNullException.ThrowIfNull(destino);
        IReadOnlyList<FieldError> recusas = ConferirAtribuicao(atuacao, vistaId, destino);
        return recusas.Count > 0
            ? Result<AtribuicaoDoJulgamento>.ValidationFailure(recusas)
            : Incluir(AtribuicaoDoJulgamento.DeQuemConduz(this, destino, atuacao.NaVotacao.Pessoa, cifrada, atuacao.NaVotacao.Instante));
    }

    /// <summary>
    /// Registra a proposta que a banca vai votar. A nova substitui a anterior, cujos votos não valem para ela. A banca incompleta
    /// já propõe: a composição se cobra de quem vota e de quem encerra a votação. A proposta ainda não leva correção de notas:
    /// só na matéria que decide a situação da pessoa ela melhora o resultado.
    /// </summary>
    /// <param name="atuacao">A pessoa que propõe, no instante do ato.</param>
    public Result<PropostaDoJulgamento> Propor(AtuacaoNoJulgamento atuacao)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        List<FieldError> recusas = RecusasNaBanca(atuacao.NaVotacao.Lugares.BancaId, () =>
            [.. atuacao.RecusasDoInicio(), .. RecusasDeQuemNaoEstaCom(atuacao), .. RecusasDaConclusao(), .. RecusasDaPropostaNova()]);
        if (recusas.Count > 0) { return Result<PropostaDoJulgamento>.ValidationFailure(recusas); }
        PropostaDoJulgamento proposta = PropostaDoJulgamento.Criar(Id, EncaminhamentoAtual!.Id, _propostas.Count + 1,
            MelhoraPelaSituacao.Basta(TipoDeDecisao),
            new(atuacao.NaVotacao.Pessoa.ContaId, atuacao.NaVotacao.Pessoa.Nome, atuacao.NaVotacao.Instante));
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
        VotoDoJulgamento voto = proposta.Votar(atuacao.NaVotacao, sentido!.Value);
        EncerrarComOUltimoVoto(proposta, atuacao.NaVotacao);
        return Result<VotoDoJulgamento>.Success(voto);
    }

    public Result<VotacaoDoJulgamento> Encerrar(AtuacaoNoJulgamento atuacao, Guid propostaId)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        ResultadoDaContagem? contagem = ContagemDaProposta(atuacao, propostaId);
        List<FieldError> recusas = RecusasDoEncerramento(atuacao, propostaId, contagem);
        return recusas.Count == 0 && contagem is SentidoApurado apurado
            ? Result<VotacaoDoJulgamento>.Success(PropostaAtual!.Encerrar(atuacao.NaVotacao, apurado, atuacao.NaVotacao.Pessoa))
            : Result<VotacaoDoJulgamento>.ValidationFailure(recusas);
    }

    /// <summary>
    /// A participação da pessoa na votação da proposta atual. Pode votar quem não teria recusado um voto de sentido diferente do
    /// que já deu.
    /// </summary>
    internal ParticipacaoNaVotacao ParticipacaoDe(AtuacaoNoJulgamento atuacao)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        if (atuacao.UmaSoPessoaDecide) { return new(Funcao: null, Voto: null, PodeVotar: false); }
        Guid propostaId = PropostaAtual?.Id ?? Guid.Empty;
        VotoDoJulgamento? voto = VotoDe(atuacao.NaVotacao.Pessoa);
        SentidoDoMotivo aindaNaoDado = voto?.Sentido == SentidoDoMotivo.Favoravel ? SentidoDoMotivo.Desfavoravel : SentidoDoMotivo.Favoravel;
        return new(
            LugarDeQuemVota(atuacao.NaVotacao, propostaId)?.FuncaoDoVoto ?? voto?.FuncaoDoVoto,
            voto?.Sentido,
            PodeVotar: RecusasDoVoto(atuacao, propostaId, aindaNaoDado).Count == 0);
    }

    /// <summary>
    /// Quantos votos a votação da proposta atual pede e já tem, sem dizer de quem são; nulo quando não há proposta ou quando
    /// uma só pessoa decide.
    /// </summary>
    internal AndamentoDaVotacao? AndamentoPara(AtuacaoNoJulgamento atuacao)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        return atuacao.UmaSoPessoaDecide ? null : PropostaAtual?.Andamento(atuacao.NaVotacao.Regra);
    }

    /// <summary>
    /// O que a consulta informa como impedimento de encerrar a votação da proposta atual. A falta de maioria fica fora: só o
    /// pedido de encerramento a informa.
    /// </summary>
    internal IReadOnlyList<FieldError> ImpedimentosDoEncerramento(AtuacaoNoJulgamento atuacao)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        Guid propostaId = PropostaAtual?.Id ?? Guid.Empty;
        ResultadoDaContagem? contagem = ContagemDaProposta(atuacao, propostaId);
        return RecusasDoEncerramento(atuacao, propostaId, contagem is ExigeNovaVotacao ? null : contagem);
    }

    /// <summary>Entre os motivos que o processo escolheu, os que servem para decidir este julgamento.</summary>
    internal IEnumerable<MotivoDeDecisaoDoProcesso> MotivosAceitos(IReadOnlyList<MotivoDeDecisaoDoProcesso> motivos) =>
        motivos.Where(motivo => motivo.Tipo == Contestada.TipoDeDecisao && motivo.Lugar == Contestada.Lugar && !motivo.EhDaFaltaDeEnvio);

    /// <summary>As recusas de devolver, para que só se cifre a justificativa de um pedido válido.</summary>
    internal IReadOnlyList<FieldError> ConferirDevolucao(AtuacaoNoJulgamento atuacao, Guid propostaId, string? justificativa)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        return RecusasNaBanca(atuacao.NaVotacao.Lugares.BancaId, () =>
        [
            .. atuacao.RecusasDoInicio(),
            .. RecusasDeQuemNaoEstaCom(atuacao),
            .. RecusasDaConclusao(),
            .. RecusasDaProposta(propostaId),
            .. PropostaInformada(propostaId) is { FavoravelSemMelhora: true } ? [] : RecusasDaVotacaoEncerrada(propostaId),
            .. JustificativaDoJulgamento.Recusas(justificativa),
        ]);
    }

    /// <summary>Devolve a proposta. O julgamento fica sem proposta até que se registre outra, com votação própria.</summary>
    public Result<DevolucaoDaProposta> Devolver(AtuacaoNoJulgamento atuacao, Guid propostaId, string? justificativa, TextoSensivelCifrado cifrada)
    {
        IReadOnlyList<FieldError> recusas = ConferirDevolucao(atuacao, propostaId, justificativa);
        return recusas.Count == 0
            ? Result<DevolucaoDaProposta>.Success(PropostaAtual!.Devolver(cifrada, atuacao.NaVotacao.Pessoa, atuacao.NaVotacao.Instante))
            : Result<DevolucaoDaProposta>.ValidationFailure(recusas);
    }

    /// <summary>As recusas de decidir, para que só se cifre a justificativa de um pedido válido.</summary>
    /// <param name="atuacao">A pessoa que decide, no instante do ato.</param>
    /// <param name="pedido">A proposta, o motivo, a justificativa e os itens do edital informados.</param>
    /// <param name="motivos">Os motivos que o processo escolheu na versão que rege o julgamento.</param>
    internal IReadOnlyList<FieldError> ConferirDecisao(
        AtuacaoNoJulgamento atuacao, PedidoDeDecisao pedido, IReadOnlyList<MotivoDeDecisaoDoProcesso> motivos)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(motivos);
        return RecusasNaBanca(atuacao.NaVotacao.Lugares.BancaId, () =>
        [
            .. atuacao.RecusasDoInicio(),
            .. RecusasDeQuemNaoEstaCom(atuacao),
            .. RecusasDaConclusao(),
            .. RecusasDaProposta(pedido.PropostaId),
            .. RecusasDoResultado(atuacao, pedido, motivos),
            .. RecusasDoMotivo(pedido, motivos),
            .. pedido.RecusasDosItens(SentidoDaDecisao(atuacao, pedido, motivos)),
            .. JustificativaDoJulgamento.Recusas(pedido.Justificativa),
        ]);
    }

    /// <summary>
    /// Decide o recurso e conclui o julgamento, no sentido apurado na votação ou, onde uma só pessoa decide, no do motivo.
    /// </summary>
    public Result<DecisaoDeRecurso> Decidir(AtuacaoNoJulgamento atuacao, PedidoDeDecisao pedido,
        IReadOnlyList<MotivoDeDecisaoDoProcesso> motivos, TextoSensivelCifrado cifrada)
    {
        IReadOnlyList<FieldError> recusas = ConferirDecisao(atuacao, pedido, motivos);
        if (recusas.Count > 0) { return Result<DecisaoDeRecurso>.ValidationFailure(recusas); }
        Decisao = NovaDecisao(atuacao, pedido, motivos, cifrada);
        return Result<DecisaoDeRecurso>.Success(Decisao);
    }

    private DecisaoDeRecurso NovaDecisao(AtuacaoNoJulgamento atuacao, PedidoDeDecisao pedido,
        IReadOnlyList<MotivoDeDecisaoDoProcesso> motivos, TextoSensivelCifrado cifrada)
    {
        ConteudoDaDecisaoDeRecurso conteudo = new(pedido.MotivoId!.Value, cifrada, pedido.ConferirItens().Value!);
        return atuacao.UmaSoPessoaDecide
            ? DecisaoDeRecurso.CriarSemVotacao(PropostaAtual!, MotivoAceito(pedido, motivos)!.Sentido, conteudo,
                atuacao.NaVotacao.Pessoa, atuacao.NaVotacao.Instante)
            : DecisaoDeRecurso.Criar(Id, PropostaAtual!.Votacao!, conteudo, atuacao.NaVotacao.Pessoa, atuacao.NaVotacao.Instante);
    }

    private IEnumerable<FieldError> RecusasDeQuemNaoEstaCom(AtuacaoNoJulgamento atuacao) =>
        RecusasDaAtribuicaoDoRecurso.DeQuemNaoEstaCom(AtribuicaoVigente, atuacao);

    private Result<AtribuicaoDoJulgamento> Incluir(AtribuicaoDoJulgamento atribuicao)
    {
        _atribuicoes.Add(atribuicao);
        return Result<AtribuicaoDoJulgamento>.Success(atribuicao);
    }

    private bool TemProposta(EncaminhamentoDoRecurso encaminhamento) =>
        _propostas.Exists(proposta => proposta.EncaminhamentoId == encaminhamento.Id);

    private bool EhDesteJulgamento(DecisaoContestadaNoRecurso recorrida) =>
        recorrida.ProcessoSeletivoId == ProcessoSeletivoId && recorrida.InscricaoId == InscricaoId && recorrida.Decisao == Contestada;

    private static void EncerrarComOUltimoVoto(PropostaDoJulgamento proposta, AtuacaoNaVotacao atuacao)
    {
        if (atuacao.Regra.Encerramento == EncerramentoDaVotacao.TodosOsTitulares &&
            VotosDaVotacao.Contar(proposta.Votos, atuacao) is SentidoApurado apurado)
        {
            proposta.Encerrar(atuacao, apurado, encerradaPor: null);
        }
    }

    /// <summary>
    /// Só a banca com que o julgamento está atua nele. Para outra, e para qualquer uma enquanto ele não foi encaminhado, ele não
    /// existe, e essa recusa vem sozinha, antes das demais.
    /// </summary>
    private List<FieldError> RecusasNaBanca(Guid bancaId, Func<IEnumerable<FieldError>> demais) =>
        EncaminhamentoAtual?.BancaId == bancaId
            ? [.. demais()]
            : [new(null, JulgamentoDeRecursoErrors.JulgamentoNaoEncontrado())];

    /// <summary>
    /// Onde uma só pessoa decide não há voto nem votação, e essa recusa vem sozinha: as demais contam votos ou conferem a
    /// composição da banca que vota.
    /// </summary>
    private List<FieldError> RecusasNaVotacao(AtuacaoNoJulgamento atuacao, Func<IEnumerable<FieldError>> demais) =>
        RecusasNaBanca(atuacao.NaVotacao.Lugares.BancaId, () => atuacao.UmaSoPessoaDecide
            ? [new(null, JulgamentoDeRecursoErrors.BancaSemVotacao())]
            : demais());

    private List<FieldError> RecusasDeQuemAssume(AtuacaoNoJulgamento atuacao) => RecusasNaAtribuicao(atuacao, () =>
        [.. RecusasDaConclusao(), .. RecusasDaAtribuicaoDoRecurso.DeAssumir(AtribuicaoVigente, atuacao)]);

    // Só onde uma só pessoa decide o recurso é entregue a alguém; na banca que vota, essa recusa vem sozinha.
    private List<FieldError> RecusasNaAtribuicao(AtuacaoNoJulgamento atuacao, Func<IEnumerable<FieldError>> demais) =>
        RecusasNaBanca(atuacao.NaVotacao.Lugares.BancaId, () => atuacao.UmaSoPessoaDecide
            ? demais()
            : [new(null, JulgamentoDeRecursoErrors.BancaComVotacao())]);

    private List<FieldError> RecusasDoVoto(AtuacaoNoJulgamento atuacao, Guid propostaId, SentidoDoMotivo? sentido) =>
        RecusasNaVotacao(atuacao, () =>
        [
            .. RecusasDoSentido(sentido),
            .. atuacao.RecusasDoInicio(),
            .. atuacao.NaVotacao.RecusasDaBancaIncompleta(),
            .. RecusasSemLugar(LugarDeQuemVota(atuacao.NaVotacao, propostaId)),
            .. RecusasDaConclusao(),
            .. RecusasDaProposta(propostaId),
            .. RecusasDaVotacaoEncerrada(propostaId),
            .. RecusasDoLugar(atuacao.NaVotacao, propostaId, sentido),
        ]);

    // Só há o que contar na proposta atual, com a votação aberta, onde a banca vota.
    private ResultadoDaContagem? ContagemDaProposta(AtuacaoNoJulgamento atuacao, Guid propostaId) =>
        !atuacao.UmaSoPessoaDecide && PropostaInformada(propostaId) is { Votacao: null } proposta
            ? VotosDaVotacao.Contar(proposta.Votos, atuacao.NaVotacao)
            : null;

    private List<FieldError> RecusasDoEncerramento(AtuacaoNoJulgamento atuacao, Guid propostaId, ResultadoDaContagem? contagem) =>
        RecusasNaVotacao(atuacao, () =>
        [
            .. atuacao.RecusasDoInicio(),
            .. atuacao.NaVotacao.RecusasDaBancaIncompleta(),
            .. RecusasDaConclusao(),
            .. RecusasDaProposta(propostaId),
            .. RecusasDaVotacaoEncerrada(propostaId),
            .. RecusasDaContagem(contagem),
        ]);

    private static IEnumerable<FieldError> RecusasDoSentido(SentidoDoMotivo? sentido)
    {
        if (sentido is not { } informado || !Enum.IsDefined(informado)) { yield return new("sentido", VotacaoDaBancaErrors.SentidoInvalido()); }
    }

    private static IEnumerable<FieldError> RecusasSemLugar(LugarDeVoto? lugar)
    {
        if (lugar is null) { yield return new(null, VotacaoDaBancaErrors.SemLugar()); }
    }

    private IEnumerable<FieldError> RecusasDaConclusao()
    {
        if (Decisao is not null) { yield return new(null, JulgamentoDeRecursoErrors.JulgamentoConcluido()); }
    }

    private IEnumerable<FieldError> RecusasDaPropostaNova()
    {
        if (PropostaAtual?.Votacao is not null) { yield return new(null, JulgamentoDeRecursoErrors.VotacaoEncerrada()); }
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

    private IEnumerable<FieldError> RecusasDoResultado(
        AtuacaoNoJulgamento atuacao, PedidoDeDecisao pedido, IReadOnlyList<MotivoDeDecisaoDoProcesso> motivos)
    {
        PropostaDoJulgamento? proposta = PropostaInformada(pedido.PropostaId);
        if (!atuacao.UmaSoPessoaDecide && proposta is { Votacao: null }) { yield return new(null, JulgamentoDeRecursoErrors.VotacaoEmCurso()); }
        else if (proposta is { ItemMelhora: false } && SentidoDaDecisao(atuacao, pedido, motivos) == SentidoDoMotivo.Favoravel)
        {
            yield return new(null, JulgamentoDeRecursoErrors.DeferimentoSemMelhora());
        }
    }

    /// <summary>
    /// O sentido em que o recurso se decide: o apurado na votação ou, onde uma só pessoa decide, o do motivo aceito; nulo enquanto
    /// não há um nem outro.
    /// </summary>
    private SentidoDoMotivo? SentidoDaDecisao(
        AtuacaoNoJulgamento atuacao, PedidoDeDecisao pedido, IReadOnlyList<MotivoDeDecisaoDoProcesso> motivos) =>
        atuacao.UmaSoPessoaDecide
            ? MotivoAceito(pedido, motivos)?.Sentido
            : PropostaInformada(pedido.PropostaId)?.Votacao?.SentidoApurado;

    /// <summary>O motivo informado, quando o julgamento o aceita.</summary>
    private MotivoDeDecisaoDoProcesso? MotivoAceito(PedidoDeDecisao pedido, IReadOnlyList<MotivoDeDecisaoDoProcesso> motivos) =>
        MotivosAceitos(motivos).FirstOrDefault(motivo => motivo.MotivoDeDecisaoOrigemId == pedido.MotivoId);

    private IEnumerable<FieldError> RecusasDoMotivo(PedidoDeDecisao pedido, IReadOnlyList<MotivoDeDecisaoDoProcesso> motivos)
    {
        if (pedido.MotivoId is not { } motivoId || motivoId == Guid.Empty)
        {
            yield return new("motivoId", JulgamentoDeRecursoErrors.MotivoNaoInformado());
        }
        else if (MotivoAceito(pedido, motivos) is not { } escolhido)
        {
            yield return new("motivoId", motivos.Any(motivo => motivo.MotivoDeDecisaoOrigemId == motivoId && motivo.EhDaFaltaDeEnvio)
                ? ParecerDaBancaErrors.MotivoInvalido() : JulgamentoDeRecursoErrors.MotivoNaoAceito());
        }
        else if (PropostaInformada(pedido.PropostaId)?.Votacao is { } votacao && votacao.SentidoApurado != escolhido.Sentido)
        {
            yield return new("motivoId", JulgamentoDeRecursoErrors.MotivoIncoerente());
        }
    }

    /// <summary>O lugar depende dos votos já dados na proposta; sem a proposta informada, é o da composição da banca.</summary>
    private LugarDeVoto? LugarDeQuemVota(AtuacaoNaVotacao atuacao, Guid propostaId) =>
        PropostaInformada(propostaId) is { } atual ? VotosDaVotacao.LugarDe(atual.Votos, atuacao) : atuacao.Lugar;

    private IEnumerable<FieldError> RecusasDoLugar(AtuacaoNaVotacao atuacao, Guid propostaId, SentidoDoMotivo? sentido) =>
        PropostaInformada(propostaId) is { } atual && VotosDaVotacao.LugarDe(atual.Votos, atuacao) is { } lugar
            ? VotosDaVotacao.RecusasDoConflito(VotosDaVotacao.ConflitoEm(atual.Votos, lugar, atuacao.Pessoa, sentido))
            : [];

    private static IEnumerable<FieldError> RecusasDaContagem(ResultadoDaContagem? contagem) => contagem switch
    {
        ExigeNovaVotacao => [new(null, JulgamentoDeRecursoErrors.VotacaoSemMaioria())],
        null => [],
        _ => contagem.RecusasPorFaltaDeVoto(),
    };

    /// <summary>O voto da pessoa que conta na proposta atual; nulo quando ela não votou ou não há proposta.</summary>
    private VotoDoJulgamento? VotoDe(PessoaDaBanca pessoa) => PropostaAtual is { } atual ? VotosDaVotacao.Da(atual.Votos, pessoa) : null;

    /// <summary>A proposta atual, quando é a informada; nula quando não é, ou quando não há proposta atual.</summary>
    private PropostaDoJulgamento? PropostaInformada(Guid propostaId) => PropostaAtual is { } atual && atual.Id == propostaId ? atual : null;
}
