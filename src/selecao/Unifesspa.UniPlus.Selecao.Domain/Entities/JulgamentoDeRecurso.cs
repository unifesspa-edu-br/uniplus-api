namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using System.Diagnostics;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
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
    public DecisaoContestada Contestada { get; private init; } = null!;
    public DateTimeOffset AbertoEm { get; private init; }

    public IReadOnlyList<RecursoDoJulgamento> Recursos => _recursos.AsReadOnly();
    public IReadOnlyList<EncaminhamentoDoRecurso> Encaminhamentos => _encaminhamentos.AsReadOnly();
    public IReadOnlyList<PropostaDoJulgamento> Propostas => _propostas.AsReadOnly();

    public EncaminhamentoDoRecurso? EncaminhamentoAtual => _encaminhamentos.MaxBy(static encaminhamento => encaminhamento.Numero);

    /// <summary>A última proposta; nula quando não há proposta ou quando o recurso foi encaminhado de novo depois dela.</summary>
    public PropostaDoJulgamento? PropostaAtual =>
        _propostas.MaxBy(static proposta => proposta.Numero) is { } ultima && ultima.EncaminhamentoId == EncaminhamentoAtual?.Id ? ultima : null;

    private JulgamentoDeRecurso() { }

    public static JulgamentoDeRecurso Abrir(Guid processoSeletivoId, Guid inscricaoId, DecisaoContestada contestada, DateTimeOffset instante)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(processoSeletivoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(inscricaoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(contestada);
        return new()
        {
            ProcessoSeletivoId = processoSeletivoId,
            InscricaoId = inscricaoId,
            Contestada = contestada,
            AbertoEm = JanelaDeTempo.EmUtc(instante)!.Value,
        };
    }

    /// <summary>Reúne ao julgamento mais uma decisão recorrida. A que já foi recebida não se repete.</summary>
    public void Receber(Guid decisaoRecorridaId)
    {
        if (_recursos.Exists(recurso => recurso.DecisaoRecorridaId == decisaoRecorridaId)) { return; }
        _recursos.Add(RecursoDoJulgamento.Criar(Id, decisaoRecorridaId));
    }

    /// <summary>Encaminha a uma banca. Com a mesma banca e a mesma versão, devolve o encaminhamento que já vale.</summary>
    public Result<EncaminhamentoDoRecurso> Encaminhar(Guid bancaId, Guid versaoRegenteId, AutoriaDoRegistro? autoria, DateTimeOffset instante)
    {
        if (EncaminhamentoAtual is { } atual && atual.BancaId == bancaId && atual.VersaoRegenteId == versaoRegenteId)
        {
            return Result<EncaminhamentoDoRecurso>.Success(atual);
        }

        EncaminhamentoDoRecurso novo = EncaminhamentoDoRecurso.Criar(Id, bancaId, versaoRegenteId, _encaminhamentos.Count + 1, autoria, instante);
        _encaminhamentos.Add(novo);
        return Result<EncaminhamentoDoRecurso>.Success(novo);
    }

    /// <summary>Registra a proposta que a banca vai votar. A nova substitui a anterior, cujos votos não valem para ela.</summary>
    public Result<PropostaDoJulgamento> Propor(bool itemMelhora, AutoriaDoRegistro autoria)
    {
        ArgumentNullException.ThrowIfNull(autoria);
        if (EncaminhamentoAtual is not { } encaminhamento)
        {
            return Result<PropostaDoJulgamento>.Failure(JulgamentoDeRecursoErrors.SemEncaminhamento());
        }

        if (PropostaAtual?.Votacao is not null) { return Result<PropostaDoJulgamento>.Failure(JulgamentoDeRecursoErrors.VotacaoEncerrada()); }
        PropostaDoJulgamento proposta = PropostaDoJulgamento.Criar(Id, encaminhamento.Id, _propostas.Count + 1, itemMelhora, autoria);
        _propostas.Add(proposta);
        return Result<PropostaDoJulgamento>.Success(proposta);
    }

    /// <summary>
    /// Registra o voto da pessoa pelo lugar que ela ocupa. No encerramento por todos os titulares, o último voto esperado
    /// encerra a votação.
    /// </summary>
    internal Result<VotoDoJulgamento> Votar(AtuacaoNoJulgamento atuacao, Guid propostaId, SentidoDoMotivo? sentido)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        List<FieldError> recusas = RecusasDoVoto(atuacao, propostaId, sentido);
        if (recusas.Count > 0) { return Result<VotoDoJulgamento>.ValidationFailure(recusas); }
        PropostaDoJulgamento proposta = PropostaAtual!;
        VotoDoJulgamento voto = proposta.VotosRegistrados.Registrar(atuacao.Lugar!, atuacao.Pessoa, sentido!.Value, atuacao.Instante);
        EncerrarComOUltimoVoto(proposta, atuacao);
        return Result<VotoDoJulgamento>.Success(voto);
    }

    internal Result<VotacaoDoJulgamento> Encerrar(AtuacaoNoJulgamento atuacao, Guid propostaId)
    {
        ArgumentNullException.ThrowIfNull(atuacao);
        ResultadoDaContagem? contagem = PropostaEmVotacao(propostaId)?.VotosRegistrados.Contar(atuacao);
        List<FieldError> recusas =
        [
            .. atuacao.RecusasDoImpedimentoEDoPrazo(),
            .. atuacao.RecusasDaBancaIncompleta(),
            .. RecusasDaProposta(propostaId),
            .. RecusasDaContagem(contagem),
        ];
        return recusas.Count == 0 && contagem is SentidoApurado apurado
            ? Result<VotacaoDoJulgamento>.Success(PropostaAtual!.Encerrar(atuacao, apurado.Sentido, atuacao.Pessoa))
            : Result<VotacaoDoJulgamento>.ValidationFailure(recusas);
    }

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
        .. RecusasSemLugar(atuacao.Lugar),
        .. RecusasDaProposta(propostaId),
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

    private IEnumerable<FieldError> RecusasDaProposta(Guid propostaId)
    {
        if (PropostaAtual is not { } atual) { yield return new(null, JulgamentoDeRecursoErrors.VotoSemProposta()); }
        else if (atual.Id != propostaId) { yield return new(null, JulgamentoDeRecursoErrors.PropostaMudou()); }
        else if (atual.Votacao is not null) { yield return new(null, JulgamentoDeRecursoErrors.VotacaoEncerrada()); }
    }

    private IEnumerable<FieldError> RecusasDoLugar(AtuacaoNoJulgamento atuacao, Guid propostaId, SentidoDoMotivo? sentido) =>
        PropostaAtual is { } atual && atual.Id == propostaId && atuacao.Lugar is { } lugar
            ? atual.VotosRegistrados.RecusasDoLugar(lugar, atuacao.Pessoa, sentido)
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
        PropostaAtual is { Votacao: null } atual && atual.Id == propostaId ? atual : null;
}
