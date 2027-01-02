namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using System.Linq.Expressions;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>A avaliação que a banca faz de uma convocação que recebeu; cada encaminhamento tem uma só.</summary>
public sealed class AvaliacaoDaConvocacao : IIdentificavel
{
    private static readonly Expression<Func<AvaliacaoDaConvocacao, SituacaoDoCadastroNaBanca>> CalculoDaSituacao = avaliacao =>
        avaliacao.ParecerVigenteId != null || avaliacao.SituacaoDaPreAnalise == Enums.SituacaoDaPreAnalise.Concluida
            ? SituacaoDoCadastroNaBanca.Concluida
        : avaliacao.DesignacaoId == null ? SituacaoDoCadastroNaBanca.Disponivel
        : SituacaoDoCadastroNaBanca.EmAnalise;

    private static readonly Expression<Func<AvaliacaoDaConvocacao, SituacaoDoCadastroNaBanca>> CalculoNaVotacao = avaliacao =>
        avaliacao.ParecerVigenteId != null ? SituacaoDoCadastroNaBanca.Concluida : SituacaoDoCadastroNaBanca.EmAnalise;

    private static readonly Func<AvaliacaoDaConvocacao, SituacaoDoCadastroNaBanca> CalcularSituacao = CalculoDaSituacao.Compile();
    private static readonly Func<AvaliacaoDaConvocacao, SituacaoDoCadastroNaBanca> CalcularNaVotacao = CalculoNaVotacao.Compile();

    public Guid Id { get; private init; }
    public Guid EncaminhamentoId { get; private init; }

    /// <summary>A designação de quem avalia, ou nula enquanto ninguém recebeu o cadastro.</summary>
    public Guid? DesignacaoId { get; private set; }

    /// <summary>O registro do histórico que deu o cadastro a quem avalia agora.</summary>
    public Guid? AtribuicaoVigenteId { get; private set; }

    /// <summary>O parecer que vale; nulo enquanto o cadastro está em análise, inclusive depois de devolvido.</summary>
    public Guid? ParecerVigenteId { get; private set; }

    /// <summary>
    /// Em que ponto está a pré-análise de quem está com o cadastro; nulo enquanto essa pessoa não a concluiu, e de novo depois de
    /// devolvida.
    /// </summary>
    public SituacaoDaPreAnalise? SituacaoDaPreAnalise { get; private set; }

    public SituacaoDoCadastroNaBanca Situacao => CalcularSituacao(this);

    /// <summary>A situação na banca que decide por votação: ninguém assume o cadastro, e por isso ele nunca fica disponível.</summary>
    public SituacaoDoCadastroNaBanca SituacaoNaVotacao => CalcularNaVotacao(this);

    private AvaliacaoDaConvocacao() { }

    /// <summary>O filtro das avaliações numa situação, pelo mesmo cálculo de <see cref="Situacao"/>.</summary>
    public static Expression<Func<AvaliacaoDaConvocacao, bool>> NaSituacao(SituacaoDoCadastroNaBanca situacao) =>
        Igual(CalculoDaSituacao, situacao);

    /// <summary>O filtro das avaliações numa situação, pelo mesmo cálculo de <see cref="SituacaoNaVotacao"/>.</summary>
    public static Expression<Func<AvaliacaoDaConvocacao, bool>> NaSituacaoDaVotacao(SituacaoDoCadastroNaBanca situacao) =>
        Igual(CalculoNaVotacao, situacao);

    private static Expression<Func<AvaliacaoDaConvocacao, bool>> Igual(
        Expression<Func<AvaliacaoDaConvocacao, SituacaoDoCadastroNaBanca>> calculo, SituacaoDoCadastroNaBanca situacao) =>
        Expression.Lambda<Func<AvaliacaoDaConvocacao, bool>>(
            Expression.Equal(calculo.Body, Expression.Constant(situacao)), calculo.Parameters);

    /// <summary>O filtro das avaliações sem resultado da banca: falta o parecer vigente ou, na pré-análise, a conclusão dela.</summary>
    public static Expression<Func<AvaliacaoDaConvocacao, bool>> SemResultado { get; } =
        Expression.Lambda<Func<AvaliacaoDaConvocacao, bool>>(
            Expression.NotEqual(CalculoDaSituacao.Body, Expression.Constant(SituacaoDoCadastroNaBanca.Concluida)), CalculoDaSituacao.Parameters);

    public static AvaliacaoDaConvocacao Do(EncaminhamentoDaConvocacao encaminhamento)
    {
        ArgumentNullException.ThrowIfNull(encaminhamento);
        return new() { Id = Guid.CreateVersion7(), EncaminhamentoId = encaminhamento.Id };
    }

    /// <summary>A recusa de quem quer assumir o cadastro que já tem avaliador, ou nula quando ele está livre. Não altera a avaliação.</summary>
    public DomainError? RecusaParaAssumir() => AtribuicaoVigenteId is null ? null : AvaliacaoDaConvocacaoErrors.JaAtribuida();

    /// <summary>
    /// A pessoa designada toma para si o cadastro que ainda não tem avaliador. Devolve o registro do histórico, que quem chama grava
    /// junto com a avaliação.
    /// </summary>
    /// <remarks>Quem chama confere antes que a designação está em exercício e é da banca do encaminhamento.</remarks>
    public Result<AtribuicaoDaAvaliacao> Assumir(DesignacaoNaBanca designacao, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(designacao);
        if (RecusaParaAssumir() is { } recusa)
        {
            return Result<AtribuicaoDaAvaliacao>.Failure(recusa);
        }

        AtribuicaoDaAvaliacao atribuicao = AtribuicaoDaAvaliacao.DeQuemAssume(this, designacao, instante);
        return TornarVigente(atribuicao);
    }

    /// <summary>
    /// A recusa de atribuir o cadastro que já tem parecer ou a pré-análise concluída, qualquer que seja o destino, ou nula quando o
    /// trabalho nele está em aberto.
    /// </summary>
    public DomainError? RecusaPorEstarConcluido() =>
        (ParecerVigenteId is null ? null : AvaliacaoDaConvocacaoErrors.JaConcluida()) ?? RecusaPorPreAnaliseConcluida();

    /// <summary>
    /// A recusa de passar a outra pessoa o cadastro que já tem parecer ou a pré-análise concluída, ou a quem já o tem; nula nos outros
    /// casos. Não altera a avaliação.
    /// </summary>
    public DomainError? RecusaParaAtribuir(DesignacaoNaBanca destino)
    {
        ArgumentNullException.ThrowIfNull(destino);
        return RecusaPorEstarConcluido()
            ?? (DesignacaoId == destino.Id ? AvaliacaoDaConvocacaoErrors.JaComAPessoaEscolhida() : null);
    }

    /// <summary>
    /// Quem conduz a banca passa o cadastro, livre ou de outra pessoa, à designação escolhida. Devolve o registro do histórico, que sucede
    /// o anterior e que quem chama grava junto com a avaliação.
    /// </summary>
    /// <remarks>Quem chama confere antes que a designação de destino está em exercício e é da banca do encaminhamento.</remarks>
    public Result<AtribuicaoDaAvaliacao> Atribuir(DesignacaoNaBanca destino, PessoaDaBanca quemAtribui, TextoSensivelCifrado justificativa,
        DateTimeOffset instante) =>
        RecusaParaAtribuir(destino) is { } recusa
            ? Result<AtribuicaoDaAvaliacao>.Failure(recusa)
            : TornarVigente(AtribuicaoDaAvaliacao.DeQuemConduz(this, destino, quemAtribui, justificativa, instante));

    /// <summary>A recusa de quem quer registrar o parecer sem ter o cadastro, ou nula quando o tem. Não altera a avaliação.</summary>
    public DomainError? RecusaParaConcluir(Guid designacaoId) =>
        DesignacaoId == designacaoId ? RecusaPorPreAnaliseConcluida() : AvaliacaoDaConvocacaoErrors.NaoAtribuidaAVoce();

    /// <summary>As recusas de concluir a pré-análise, na ordem em que o ato as dá e a leitura as mostra.</summary>
    public IReadOnlyList<DomainError> RecusasParaConcluirPreAnalise(Guid designacaoId, bool semEnvio)
    {
        DomainError?[] recusas = [RecusaParaConcluir(designacaoId), semEnvio ? AvaliacaoDaConvocacaoErrors.SemEnvio() : null];
        return [.. recusas.OfType<DomainError>()];
    }

    /// <summary>As recusas de reabrir a pré-análise, na ordem em que o ato as dá e a leitura as mostra.</summary>
    /// <param name="designacaoId">A designação de quem pede.</param>
    /// <param name="paraRever">Os formulários que a banca confere, ou nulo quando não há o que conferir neles.</param>
    public IReadOnlyList<DomainError> RecusasParaReabrir(Guid designacaoId, IReadOnlyCollection<FormularioConferido>? paraRever)
    {
        DomainError?[] pelaSituacao = [RecusaPorEstarComOutraPessoa(designacaoId), RecusaPorPreAnaliseNaoConcluida()];
        DomainError[] recusas = [.. pelaSituacao.OfType<DomainError>()];
        return recusas.Length > 0 || paraRever is null ? recusas : ReenvioParaRever.Recusas(paraRever);
    }

    /// <param name="ultima">A conclusão mais recente da avaliação, de onde vem o número da nova; nulo na primeira.</param>
    public Result<ConclusaoDaPreAnalise> ConcluirPreAnalise(DesignacaoNaBanca designacao, ConclusaoCifrada cifrada,
        IReadOnlyCollection<Guid> comprovantes, ConclusaoDaPreAnalise? ultima, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(designacao);
        ConferirUltimaConclusao(ultima);
        if (RecusaParaConcluir(designacao.Id) is { } recusa)
        {
            return Result<ConclusaoDaPreAnalise>.Failure(recusa);
        }

        ConclusaoDaPreAnalise conclusao = ConclusaoDaPreAnalise.Registrar(
            this, designacao.Pessoa, cifrada, comprovantes, (ultima?.Numero ?? 0) + 1, instante);
        SituacaoDaPreAnalise = Enums.SituacaoDaPreAnalise.Concluida;
        return Result<ConclusaoDaPreAnalise>.Success(conclusao);
    }

    private DomainError? RecusaPorEstarComOutraPessoa(Guid designacaoId) =>
        DesignacaoId == designacaoId ? null : AvaliacaoDaConvocacaoErrors.NaoAtribuidaAVoce();

    public DomainError? RecusaPorPreAnaliseNaoConcluida() =>
        SituacaoDaPreAnalise == Enums.SituacaoDaPreAnalise.Concluida ? null : PreAnaliseErrors.NaoConcluida();

    /// <summary>Quem concluiu volta a trabalhar no cadastro, para rever o que a pessoa reenviou.</summary>
    /// <param name="ultima">A conclusão que se reabre, a mais recente da avaliação.</param>
    public Result<ReaberturaDaPreAnalise> Reabrir(
        DesignacaoNaBanca designacao, ConclusaoDaPreAnalise ultima, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(designacao);
        ArgumentNullException.ThrowIfNull(ultima);
        ConferirUltimaConclusao(ultima);
        if ((RecusaPorEstarComOutraPessoa(designacao.Id) ?? RecusaPorPreAnaliseNaoConcluida()) is { } recusa)
        {
            return Result<ReaberturaDaPreAnalise>.Failure(recusa);
        }

        ReaberturaDaPreAnalise reabertura = ReaberturaDaPreAnalise.Da(
            Guid.CreateVersion7(), ultima, designacao.Pessoa, justificativa: null, instante);
        SituacaoDaPreAnalise = Enums.SituacaoDaPreAnalise.Reaberta;
        return Result<ReaberturaDaPreAnalise>.Success(reabertura);
    }

    /// <summary>
    /// Quem conduz a banca de análise devolve a pré-análise concluída a quem a fez: o cadastro volta a estar sob análise, e conta no
    /// limite de quem está com ele, até a nova conclusão.
    /// </summary>
    /// <param name="ultima">A conclusão que deixa de valer, a mais recente da avaliação.</param>
    /// <param name="quemDevolve">Quem conduz a banca de análise.</param>
    /// <param name="devolucao">O identificador da devolução e a justificativa cifrada com ele.</param>
    /// <param name="instante">Quando se devolve.</param>
    public Result<ReaberturaDaPreAnalise> DevolverPreAnalise(ConclusaoDaPreAnalise ultima, PessoaDaBanca quemDevolve,
        (Guid Id, TextoSensivelCifrado Justificativa) devolucao, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(ultima);
        ArgumentNullException.ThrowIfNull(quemDevolve);
        ArgumentNullException.ThrowIfNull(devolucao.Justificativa, nameof(devolucao));
        ConferirUltimaConclusao(ultima);
        if (RecusaPorPreAnaliseNaoConcluida() is { } recusa)
        {
            return Result<ReaberturaDaPreAnalise>.Failure(recusa);
        }

        ReaberturaDaPreAnalise reabertura = ReaberturaDaPreAnalise.Da(
            devolucao.Id, ultima, quemDevolve, devolucao.Justificativa, instante);
        SituacaoDaPreAnalise = null;
        return Result<ReaberturaDaPreAnalise>.Success(reabertura);
    }

    private void ConferirUltimaConclusao(ConclusaoDaPreAnalise? ultima)
    {
        bool deOutraAvaliacao = ultima is not null && ultima.AvaliacaoId != Id;
        bool faltaAQueSeReabriu = ultima is null && SituacaoDaPreAnalise == Enums.SituacaoDaPreAnalise.Reaberta;
        if (deOutraAvaliacao || faltaAQueSeReabriu)
        {
            throw new ArgumentException("A conclusão informada não é a última da avaliação.", nameof(ultima));
        }
    }

    private DomainError? RecusaPorPreAnaliseConcluida() =>
        SituacaoDaPreAnalise == Enums.SituacaoDaPreAnalise.Concluida ? PreAnaliseErrors.JaConcluida() : null;

    /// <summary>
    /// Quem tem o cadastro registra o parecer, que passa a ser o vigente e substitui o último. Devolve o registro, que quem chama grava
    /// junto com a avaliação.
    /// </summary>
    /// <param name="designacao">A designação de quem assina.</param>
    /// <param name="conferido">O parecer que passou por todas as conferências.</param>
    /// <param name="cifrado">O conteúdo do mesmo parecer, já cifrado.</param>
    /// <param name="comprovantes">Os comprovantes de todos os envios que quem assina leu.</param>
    /// <param name="ultimoParecer">O último parecer registrado, mesmo que o cadastro tenha sido devolvido depois; nulo quando não há.</param>
    /// <param name="instante">O instante do registro.</param>
    public Result<ParecerDaBanca> Concluir(DesignacaoNaBanca designacao, ParecerConferido conferido, ParecerCifrado cifrado,
        IReadOnlyCollection<Guid> comprovantes, ParecerDaBanca? ultimoParecer, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(designacao);
        ConferirUltimoParecer(ultimoParecer);
        if (RecusaParaConcluir(designacao.Id) is { } recusa)
        {
            return Result<ParecerDaBanca>.Failure(recusa);
        }

        ParecerDaBanca parecer = ParecerDaBanca.Registrar(
            this, designacao.Pessoa, conferido, cifrado, comprovantes, ultimoParecer, instante);
        ParecerVigenteId = parecer.Id;
        return Result<ParecerDaBanca>.Success(parecer);
    }

    /// <summary>
    /// Registra o parecer final da votação que decidiu o cadastro, que passa a ser o vigente e substitui o último. Devolve o registro,
    /// que quem chama grava junto com a avaliação.
    /// </summary>
    /// <remarks>
    /// Quem chama confere antes o acesso de quem assina e as recusas de <see cref="VotacoesDaAvaliacao.ConferirParecerFinal"/>.
    /// </remarks>
    /// <param name="votacao">A votação que <see cref="VotacoesDaAvaliacao.ConferirParecerFinal"/> devolveu.</param>
    /// <param name="designacao">A designação de quem assina.</param>
    /// <param name="preparado">O conteúdo do parecer, em claro e cifrado.</param>
    /// <param name="comprovantes">Os comprovantes de todos os envios que quem assina leu.</param>
    /// <param name="ultimoParecer">O último parecer registrado; nulo quando não há.</param>
    /// <param name="instante">O instante do registro.</param>
    public ParecerDaBanca ConcluirPelaVotacao(VotacaoDaAvaliacao votacao, DesignacaoNaBanca designacao, ParecerFinalPreparado preparado,
        IReadOnlyCollection<Guid> comprovantes, ParecerDaBanca? ultimoParecer, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(votacao);
        ArgumentNullException.ThrowIfNull(preparado);
        ConferirUltimoParecer(ultimoParecer);
        ConferirVotacao(votacao, preparado);
        ParecerDaBanca parecer = ParecerDaBanca.DaVotacao(
            votacao, designacao, preparado.Cifrado, comprovantes, ultimoParecer, instante);
        ParecerVigenteId = parecer.Id;
        return parecer;
    }

    /// <summary>
    /// A recusa de devolver o cadastro sem parecer vigente nem votação que o tenha decidido, ou nula quando há um dos dois. Não altera
    /// a avaliação.
    /// </summary>
    /// <param name="decidida">A <see cref="VotacoesDaAvaliacao.Decisiva"/>; nula na banca de ato individual.</param>
    public DomainError? RecusaParaDevolver(VotacaoDaAvaliacao? decidida) =>
        ParecerVigenteId is null && decidida is null ? AvaliacaoDaConvocacaoErrors.NaoConcluida() : null;

    /// <summary>
    /// Quem conduz a banca devolve o cadastro para nova análise: no ato individual, com a mesma pessoa; na banca que vota, em nova
    /// votação. O parecer, quando há, deixa de ser o vigente e continua gravado. Devolve o registro, que quem chama grava junto com a
    /// avaliação.
    /// </summary>
    /// <param name="devolucaoId">O identificador da devolução, que a justificativa cifrada leva.</param>
    /// <param name="quemDevolve">A pessoa que devolve.</param>
    /// <param name="justificativa">O motivo, já cifrado.</param>
    /// <param name="instante">O instante da devolução.</param>
    /// <param name="decidida">A <see cref="VotacoesDaAvaliacao.Decisiva"/>, que só se usa quando não há parecer vigente.</param>
    public Result<DevolucaoDaAvaliacao> Devolver(Guid devolucaoId, PessoaDaBanca quemDevolve, TextoSensivelCifrado justificativa,
        DateTimeOffset instante, VotacaoDaAvaliacao? decidida = null)
    {
        ArgumentNullException.ThrowIfNull(justificativa);
        if (RecusaParaDevolver(decidida) is { } recusa)
        {
            return Result<DevolucaoDaAvaliacao>.Failure(recusa);
        }

        DevolucaoDaAvaliacao devolucao = ParecerVigenteId is null
            ? DevolucaoDaAvaliacao.DaVotacaoSemParecer(this, decidida!, devolucaoId, quemDevolve, justificativa, instante)
            : DevolucaoDaAvaliacao.DoParecerVigente(this, devolucaoId, quemDevolve, justificativa, instante);
        ParecerVigenteId = null;
        return Result<DevolucaoDaAvaliacao>.Success(devolucao);
    }

    private void ConferirUltimoParecer(ParecerDaBanca? ultimoParecer)
    {
        bool deOutraAvaliacao = ultimoParecer is not null && ultimoParecer.AvaliacaoId != Id;
        bool diferenteDoVigente = ParecerVigenteId is not null && ultimoParecer?.Id != ParecerVigenteId;
        if (deOutraAvaliacao || diferenteDoVigente)
        {
            throw new ArgumentException("O parecer informado não é o último da avaliação.", nameof(ultimoParecer));
        }
    }

    // O sentido do parecer é o que a votação apurou; o conteúdo com outro sentido, ou de outro registro, é erro de quem chama.
    private void ConferirVotacao(VotacaoDaAvaliacao votacao, ParecerFinalPreparado preparado)
    {
        if (votacao.AvaliacaoId != Id || votacao.Resultado is not { } resultado)
        {
            throw new ArgumentException("A votação não decidiu esta avaliação.", nameof(votacao));
        }

        ConteudoDoParecer conteudo = preparado.EmClaro.Conteudo;
        bool defere = resultado.Apuracao.Sentido == SentidoDoMotivo.Favoravel;
        if (conteudo.Deferida != defere || conteudo.ParecerId != preparado.Cifrado.Id)
        {
            throw new ArgumentException("O conteúdo preparado não é o do parecer desta votação.", nameof(preparado));
        }
    }

    private Result<AtribuicaoDaAvaliacao> TornarVigente(AtribuicaoDaAvaliacao atribuicao)
    {
        DesignacaoId = atribuicao.DesignacaoId;
        AtribuicaoVigenteId = atribuicao.Id;
        // O cadastro reaberto que passa a outra pessoa é trabalho comum dela, e conta no limite dela.
        SituacaoDaPreAnalise = null;
        return Result<AtribuicaoDaAvaliacao>.Success(atribuicao);
    }
}
