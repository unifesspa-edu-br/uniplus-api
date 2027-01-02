namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A sessão que uma banca marcou com pessoas convocadas de uma chamada (UNI-REQ-0662). Cada operação tem dois passos: a conferência
/// recebe os dados já lidos e devolve todas as recusas; a gravação recebe só o que foi conferido.
/// </summary>
/// <remarks>
/// As conferências recebem também as recusas que quem chama já encontrou no pedido, como o campo obrigatório ausente e a quantidade
/// de participantes, e as devolvem no lugar delas na ordem. O dado que elas recusam chega nulo e não é conferido.
/// </remarks>
public sealed class SessaoAgendada : EntityBase
{
    public const int ComprimentoMaximoDoLocal = SessaoDaBanca.ComprimentoMaximoDoLocal;

    public Guid ProcessoSeletivoId { get; private init; }
    public Guid BancaId { get; private init; }
    public Guid ChamadaId { get; private init; }

    /// <summary>A versão da configuração que rege a chamada.</summary>
    public Guid VersaoConfiguracaoId { get; private init; }

    /// <summary>A forma que a banca declara na versão da chamada; não muda depois.</summary>
    public FormaDaSessao Forma { get; private init; }

    public DateTimeOffset IniciaEm { get; private set; }
    public DateTimeOffset TerminaEm { get; private set; }
    public JanelaDeTempo Periodo => new(IniciaEm, TerminaEm);

    /// <summary>O local da sessão presencial; nulo na videoconferência.</summary>
    public string? Local { get; private set; }

    /// <summary>O link da sala em que a pessoa convocada é ouvida; nulo enquanto não há link. Agendar e alterar não o mudam.</summary>
    public LinkDaSalaCifrado? LinkDaEntrevista { get; private set; }

    /// <summary>O link da sala em que só a banca se reúne, com as mesmas regras; a pessoa convocada nunca o vê.</summary>
    public LinkDaSalaCifrado? LinkDaDiscussao { get; private set; }

    /// <summary>As salas criadas no Google; nulas na presencial e na sessão que ainda não as pediu.</summary>
    public SalasDaSessao? Salas { get; private set; }

    /// <summary>Cresce em toda alteração, entrada ou saída de participante e registro de presença; quem altera informa a versão que leu.</summary>
    public int VersaoDaSessao { get; private set; }

    /// <summary>O ETag forte da sessão: identifica a versão dela, e não o conteúdo da resposta.</summary>
    public string ETag => ETagDaVersao(VersaoDaSessao);

    /// <summary>Cresce só quando muda algo que a pessoa convocada precisa saber.</summary>
    public int NumeroDoAviso { get; private set; }

    /// <summary>Cresce a cada alteração; zero enquanto não há nenhuma.</summary>
    public int NumeroDaUltimaAlteracao { get; private set; }

    /// <summary>Cresce quando o início ou o término da sessão muda.</summary>
    public int NumeroDaRemarcacao { get; private set; }

    public string? AgendadaPorEmissor { get; private init; }
    public string? AgendadaPorContaId { get; private init; }
    public DateTimeOffset AgendadaEm { get; private init; }

    /// <summary>Se o sistema marcou a sessão e o horário ainda não foi remarcado.</summary>
    public bool MarcadaPeloSistema => AgendadaPorEmissor is null && AgendadaPorContaId is null && NumeroDaRemarcacao == 0;

    private SessaoAgendada() { }

    /// <summary>Pede as salas da sessão com pessoas e cancela as da sessão que ficou sem ninguém.</summary>
    public void AtualizarSalas(bool temPessoas)
    {
        if (Forma == FormaDaSessao.Presencial) return;
        if (!temPessoas) { Salas?.Cancelar(); RegistrarLinksDasSalas(null, null); }
        else if (Salas is null) Salas = SalasDaSessao.PorCriar(LinkDaEntrevista is not null, LinkDaDiscussao is not null);
        else Salas.Reconfigurar();
    }

    public void RegistrarLinksDasSalas(LinkDaSalaCifrado? entrevista, LinkDaSalaCifrado? discussao)
    {
        if (Salas is null) return;
        LinkDaEntrevista = LinkDaSala(Salas.Entrevista, LinkDaEntrevista, entrevista);
        LinkDaDiscussao = LinkDaSala(Salas.Discussao, LinkDaDiscussao, discussao);
    }

    private static LinkDaSalaCifrado? LinkDaSala(SalaDaSessao sala, LinkDaSalaCifrado? gravado, LinkDaSalaCifrado? recebido) =>
        sala.Situacao == SituacaoDaSala.LinkInformado ? gravado
        : sala.SalaId is null || sala.Situacao is SituacaoDaSala.PorCancelar or SituacaoDaSala.Cancelada ? null
        : sala.Situacao == SituacaoDaSala.Pronta ? gravado ?? recebido : gravado;

    /// <summary>O ETag forte de uma versão da sessão, para quem só tem o número dela.</summary>
    public static string ETagDaVersao(int versaoDaSessao) => string.Create(CultureInfo.InvariantCulture, $"\"{versaoDaSessao}\"");

    /// <param name="banca">A banca e a chamada da sessão.</param>
    /// <param name="pedida">Os dados do pedido.</param>
    /// <param name="participantes">As convocações do pedido e se ele traz o motivo da remarcação.</param>
    /// <param name="avaliacoes">As avaliações lidas dessas convocações; nula quando a quantidade ou a chamada foi recusada.</param>
    /// <param name="regras">O que a chamada permite; nulo quando a chamada não foi informada ou não existe.</param>
    /// <param name="recusasDoPedido">As recusas já encontradas no pedido, que saem primeiro.</param>
    /// <param name="agora">O instante lido depois da última trava.</param>
    public static Result<AgendamentoConferido> ConferirAgendamento(BancaNaChamada banca, SessaoPedida pedida,
        ParticipantesPedidos participantes, IReadOnlyCollection<AvaliacaoNaAgenda>? avaliacoes, RegrasDaChamada? regras,
        IReadOnlyList<FieldError> recusasDoPedido, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(pedida);
        ArgumentNullException.ThrowIfNull(participantes);
        DateTimeOffset instante = EmUtc(agora);
        ConferenciaDosParticipantes conferencia = ConferenciaDosParticipantes.De(banca, participantes.Todos, avaliacoes);
        return Concluir<AgendamentoConferido>(recusasDoPedido,
            ConferenciaDaAgenda.DoAgendamento(pedida, conferencia, regras, participantes.MotivoInformado, instante),
            () => new(banca, Lidas(regras), Completa(pedida), conferencia.Aceitos(), instante));
    }

    /// <summary>
    /// Cria a sessão e as participações dela, com o primeiro número de aviso. A versão das sessões de onde saem pessoas também cresce.
    /// </summary>
    public static (SessaoAgendada Sessao, IReadOnlyList<ParticipanteDaSessao> Participantes) Agendar(
        AgendamentoConferido conferido, TextoSensivelCifrado? motivoDaRemarcacao, PessoaDaBanca? autor)
    {
        ArgumentNullException.ThrowIfNull(conferido);
        if (conferido.Participantes.Any(p => p.ParticipacaoAnteriorId is not null)) ArgumentNullException.ThrowIfNull(autor);
        SessaoAgendada sessao = Nova(conferido, autor);
        sessao.Gravar(conferido.Pedida);
        return (sessao, sessao.CriarParticipacoes(conferido.Participantes, motivoDaRemarcacao, autor, conferido.Instante));
    }

    /// <summary>Alterar a sessão ou incluir participantes exige o <c>If-Match</c>: sem ele, nada se lê nem se trava.</summary>
    public static Result ExigirPrecondicao(PrecondicaoIfMatch precondicao)
    {
        ArgumentNullException.ThrowIfNull(precondicao);
        return precondicao.Presente ? Result.Success() : Result.Failure(SessaoDaBancaErrors.PrecondicaoRequerida());
    }

    /// <summary>Confere se quem altera leu a sessão como ela está.</summary>
    public Result ConferirPrecondicao(PrecondicaoIfMatch precondicao)
    {
        Result exigida = ExigirPrecondicao(precondicao);
        return exigida.IsFailure || precondicao.Casa(ETag) ? exigida : Result.Failure(SessaoDaBancaErrors.PrecondicaoFalhou());
    }

    /// <summary>Confere a alteração do início, do término e do local, que não mudam durante a sessão.</summary>
    /// <param name="pedida">O período do pedido, mesmo quando não muda, e o local quando muda.</param>
    /// <param name="regras">As regras da chamada e a composição da banca.</param>
    /// <param name="remarcacao">O que o registro da banca permite, lido depois da última trava, e se o pedido traz o motivo.</param>
    /// <param name="recusasDoPedido">As recusas já encontradas nos campos do pedido.</param>
    /// <param name="agora">O instante lido depois da última trava.</param>
    public Result<AlteracaoConferida> ConferirAlteracao(SessaoPedida pedida, RegrasDaChamada regras, RemarcacaoDaSessao remarcacao,
        IReadOnlyList<FieldError> recusasDoPedido, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(pedida);
        ArgumentNullException.ThrowIfNull(regras);
        ArgumentNullException.ThrowIfNull(remarcacao);
        DateTimeOffset instante = EmUtc(agora);
        SessaoPedida alterada = pedida.MantendoOLocal(Local);
        bool exigeMotivo = MudouOPeriodo(alterada) && remarcacao.Situacao == SituacaoParaRemarcar.ExigeMotivo;
        return Concluir<AlteracaoConferida>([], ConferenciaDaAgenda.DaAlteracao(this, alterada, regras, remarcacao, recusasDoPedido, instante),
            () => new(this, Completa(alterada), exigeMotivo, instante));
    }

    /// <summary>
    /// Muda a sessão e devolve o registro de como ela estava, que quem chama grava junto. O número do aviso também cresce, porque o
    /// horário e o local interessam às pessoas da sessão.
    /// </summary>
    /// <param name="conferida">A alteração conferida sobre esta sessão, sem outra mudança no meio.</param>
    /// <param name="motivoDaRemarcacao">O motivo cifrado, guardado só quando a sessão o exige.</param>
    /// <param name="autor">Quem altera; nulo quando é o sistema.</param>
    /// <param name="participacoesVigentes">As participações que ainda valem na sessão, lidas depois da última trava; cada uma é avisada.</param>
    public AlteracaoDaSessao Alterar(AlteracaoConferida conferida, TextoSensivelCifrado? motivoDaRemarcacao, PessoaDaBanca? autor,
        IReadOnlyCollection<Guid> participacoesVigentes)
    {
        ArgumentNullException.ThrowIfNull(conferida);
        ArgumentNullException.ThrowIfNull(participacoesVigentes);
        ExigirAMesmaSessao(conferida.SessaoId, conferida.VersaoDaSessao);
        TextoSensivelCifrado? motivo = MotivoAGuardar(conferida.ExigeMotivo, motivoDaRemarcacao);
        AlteracaoDaSessao alteracao = AlteracaoDaSessao.Registrar(this, autor, conferida.Instante, motivo);
        if (MudouOPeriodo(conferida.Pedida)) NumeroDaRemarcacao++;
        Gravar(conferida.Pedida);
        NumeroDaUltimaAlteracao = alteracao.Numero;
        NumeroDoAviso++;
        VersaoDaSessao++;
        AvisarAsPessoas(participacoesVigentes, conferida.Instante, ehAlteracao: true);
        return alteracao;
    }

    /// <param name="participantes">As convocações do pedido e se ele traz o motivo da remarcação.</param>
    /// <param name="avaliacoes">As avaliações lidas dessas convocações; nula quando a quantidade foi recusada.</param>
    /// <param name="regras">As regras da chamada e a composição da banca.</param>
    /// <param name="convocacoesQueJaParticiparam">As convocações de todas as participações da sessão, inclusive as que deixaram de valer.</param>
    /// <param name="recusasDoPedido">As recusas já encontradas no pedido, que saem depois da do momento da sessão.</param>
    /// <param name="agora">O instante lido depois da última trava.</param>
    public Result<InclusaoConferida> ConferirInclusao(ParticipantesPedidos participantes, IReadOnlyCollection<AvaliacaoNaAgenda>? avaliacoes,
        RegrasDaChamada regras, IReadOnlyCollection<Guid> convocacoesQueJaParticiparam, IReadOnlyList<FieldError> recusasDoPedido, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(participantes);
        ArgumentNullException.ThrowIfNull(regras);
        DateTimeOffset instante = EmUtc(agora);
        if (RecusaParaIncluirParticipantes(instante) is { } recusa)
        {
            return Result<InclusaoConferida>.Failure(recusa);
        }

        ConferenciaDosParticipantes conferencia = ConferenciaDosParticipantes.De(new(ProcessoSeletivoId, BancaId, ChamadaId), participantes.Todos, avaliacoes);
        return Concluir<InclusaoConferida>(recusasDoPedido,
            ConferenciaDaAgenda.DaInclusao(this, conferencia, regras, convocacoesQueJaParticiparam, participantes.MotivoInformado, instante),
            () => new(this, conferencia.Aceitos(), instante));
    }

    /// <summary>
    /// Cria as participações conferidas. Não muda o número do aviso: cada pessoa incluída é avisada com o atual. A versão das sessões
    /// de onde saem pessoas também cresce.
    /// </summary>
    public IReadOnlyList<ParticipanteDaSessao> Incluir(InclusaoConferida conferida, TextoSensivelCifrado? motivoDaRemarcacao, PessoaDaBanca autor)
    {
        ArgumentNullException.ThrowIfNull(conferida);
        ArgumentNullException.ThrowIfNull(autor);
        ExigirAMesmaSessao(conferida.SessaoId, conferida.VersaoDaSessao);
        VersaoDaSessao++;
        return CriarParticipacoes(conferida.Participantes, motivoDaRemarcacao, autor, conferida.Instante);
    }

    /// <summary>
    /// Quais links das salas não podem ser informados, conforme a forma da sessão e a situação de cada sala.
    /// </summary>
    public RecusasDosLinks RecusasParaInformarLinks(bool integracaoLigada)
    {
        if (Forma != FormaDaSessao.Videoconferencia)
            return new(SessaoDaBancaErrors.LinkNaSessaoPresencial(), SessaoDaBancaErrors.LinkNaSessaoPresencial());
        return new(RecusaDaSala(Salas?.Entrevista, integracaoLigada), RecusaDaSala(Salas?.Discussao, integracaoLigada));
    }

    private static DomainError? RecusaDaSala(SalaDaSessao? sala, bool integracaoLigada) =>
        sala is null || sala.AceitaLinkInformado(integracaoLigada) ? null : SessaoDaBancaErrors.SalaAindaEmCriacao();

    /// <summary>Confere os links informados à mão.</summary>
    /// <param name="pedidos">Os links do pedido; o que ele não envia fica como está.</param>
    /// <param name="gravados">Os links que a sessão já tem, em claro.</param>
    /// <param name="agora">O instante lido depois da última trava.</param>
    public Result<LinksConferidos> ConferirLinks(LinksPedidos pedidos, LinksAbertos gravados, DateTimeOffset agora, bool integracaoLigada)
    {
        ArgumentNullException.ThrowIfNull(pedidos);
        ArgumentNullException.ThrowIfNull(gravados);
        Result<LinksAbertos> mudam = ConferenciaDosLinks.Conferir(RecusasParaInformarLinks(integracaoLigada), pedidos, gravados);
        return mudam.IsSuccess
            ? Result<LinksConferidos>.Success(new(this, mudam.Value!,
                trocaOLinkDaEntrevista: gravados.Entrevista is not null && mudam.Value!.Entrevista is not null, EmUtc(agora)))
            : Result<LinksConferidos>.ValidationFailure(mudam.Errors);
    }

    /// <summary>
    /// Grava os links conferidos e devolve o registro de como a sessão estava, que quem chama grava junto. O número do aviso só cresce
    /// quando o link da entrevista dá lugar a outro, e então avisa as participações vigentes. O primeiro link e o da discussão não geram aviso.
    /// </summary>
    /// <param name="conferidos">Os links conferidos sobre esta sessão, sem outra mudança no meio.</param>
    /// <param name="entrevista">O link da entrevista já cifrado; nulo quando fica como está.</param>
    /// <param name="discussao">O link da discussão já cifrado; nulo quando fica como está.</param>
    /// <param name="autor">Quem informa.</param>
    /// <param name="participacoesVigentes">As participações que ainda valem na sessão, lidas depois da última trava.</param>
    public AlteracaoDaSessao InformarLinks(
        LinksConferidos conferidos, LinkDaSalaCifrado? entrevista, LinkDaSalaCifrado? discussao, PessoaDaBanca autor,
        IReadOnlyCollection<Guid> participacoesVigentes)
    {
        ArgumentNullException.ThrowIfNull(conferidos);
        ArgumentNullException.ThrowIfNull(autor);
        ArgumentNullException.ThrowIfNull(participacoesVigentes);
        ExigirAMesmaSessao(conferidos.SessaoId, conferidos.VersaoDaSessao);
        AlteracaoDaSessao alteracao = AlteracaoDaSessao.Registrar(this, autor, conferidos.Instante);
        LinkDaEntrevista = entrevista ?? LinkDaEntrevista;
        LinkDaDiscussao = discussao ?? LinkDaDiscussao;
        Salas?.InformarLinks(conferidos.Entrevista is not null, conferidos.Discussao is not null);
        NumeroDaUltimaAlteracao = alteracao.Numero;
        NumeroDoAviso += conferidos.TrocaOLinkDaEntrevista ? 1 : 0;
        VersaoDaSessao++;
        if (conferidos.TrocaOLinkDaEntrevista) AvisarAsPessoas(participacoesVigentes, conferidos.Instante, ehAlteracao: true);
        return alteracao;
    }

    /// <summary>
    /// Confere os registros de presença e de falta de pessoas da sessão. Só o resultado publicado e a sessão que não começou saem antes
    /// das recusas do pedido; nenhuma recusa interrompe as demais.
    /// </summary>
    /// <remarks>
    /// Na sessão que ficou antes do primeiro dia permitido, só se corrige o que já vale. A falta espera o início mais a tolerância.
    /// </remarks>
    /// <param name="pedidas">Os registros do pedido e as recusas que ele tem por si.</param>
    /// <param name="lidas">O que decide se eles são aceitos, lido depois da última trava.</param>
    /// <param name="agora">O instante lido depois da última trava.</param>
    public Result<PresencasConferidas> ConferirPresencas(PresencasPedidas pedidas, PresencasLidas lidas, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(pedidas);
        ArgumentNullException.ThrowIfNull(lidas);
        DateTimeOffset instante = EmUtc(agora);
        ConferenciaDasPresencas conferencia = PrepararConferencia(pedidas, lidas, instante);
        return Concluir<PresencasConferidas>([.. RecusasDaPresenca(lidas, instante), .. pedidas.Recusas],
            [.. conferencia.Recusas(), .. ConferenciaDasPresencas.DaJustificativa([conferencia], pedidas.JustificativaInformada)],
            () => new(this, conferencia.Aceitas(), instante));
    }

    internal ConferenciaDasPresencas PrepararConferencia(PresencasPedidas pedidas, PresencasLidas lidas, DateTimeOffset instante) =>
        ConferenciaDasPresencas.De(pedidas, lidas,
            new(RecusaDoRegistroNovo(lidas.PrimeiroDia), RecusaDaFaltaNaTolerancia(lidas.ToleranciaDeAtrasoEmMinutos, instante)));

    internal IEnumerable<FieldError> RecusasDaPresenca(PresencasLidas lidas, DateTimeOffset instante) =>
        RecusasParaRegistrarPresenca(lidas.ResultadoPublicado, instante).Select(static recusa => new FieldError(null, recusa));

    /// <summary>Cria os registros conferidos. Não muda o número do aviso, porque a pessoa convocada não é avisada deles.</summary>
    /// <param name="conferidas">Os registros conferidos sobre esta sessão, sem outra mudança no meio.</param>
    /// <param name="justificativa">A justificativa dos que corrigem outro; nula quando nenhum corrige.</param>
    /// <param name="autor">Quem registra.</param>
    public IReadOnlyList<PresencaNaSessao> RegistrarPresencas(PresencasConferidas conferidas, TextoSensivelCifrado? justificativa, PessoaDaBanca autor)
    {
        ArgumentNullException.ThrowIfNull(conferidas);
        ArgumentNullException.ThrowIfNull(autor);
        ExigirAMesmaSessao(conferidas.SessaoId, conferidas.VersaoDaSessao);
        VersaoDaSessao++;
        return [.. conferidas.Registros.Select(registro =>
            PresencaNaSessao.Registrar(registro, NumeroDaRemarcacao, justificativa, autor, conferidas.Instante))];
    }

    /// <summary>Se quem conduz a banca pode registrar ou corrigir agora a presença de alguém da sessão.</summary>
    public AcaoDaSessao RegistrarPresenca(SituacaoDaSessaoNoRegistro situacao, DateTimeOffset agora) =>
        AcaoDaSessao.De(RecusaDeTodoRegistro(situacao, EmUtc(agora)));

    /// <summary>Se quem conduz a banca pode registrar agora a falta de alguém da sessão.</summary>
    /// <param name="situacao">O que da sessão decide o registro.</param>
    /// <param name="toleranciaEmMinutos">A tolerância de atraso que valia quando a sessão foi marcada; nula quando não informada.</param>
    /// <param name="agora">O instante da consulta.</param>
    public AcaoDaSessao RegistrarFalta(SituacaoDaSessaoNoRegistro situacao, int? toleranciaEmMinutos, DateTimeOffset agora)
    {
        DateTimeOffset instante = EmUtc(agora);
        return AcaoDaSessao.De(RecusaDeTodoRegistro(situacao, instante) ?? RecusaDaFaltaNaTolerancia(toleranciaEmMinutos, instante));
    }

    /// <summary>Se uma pessoa da sessão pode ser marcada agora em outra.</summary>
    /// <param name="situacao">O que o registro da banca sobre a pessoa permite.</param>
    /// <param name="agora">O instante da consulta.</param>
    public AcaoDaSessao RemarcarPessoa(SituacaoParaRemarcar situacao, DateTimeOffset agora) =>
        AcaoDaSessao.DeRemarcacao(RecusaParaRemarcar(situacao, EmUtc(agora)), situacao);

    /// <summary>O que se pode fazer agora com a sessão. Incluir responde por uma pessoa que nunca esteve nela.</summary>
    /// <param name="convocacoesQueJaParticiparam">As convocações de todas as participações da sessão, inclusive as que deixaram de valer.</param>
    /// <param name="primeiroDia">O primeiro dia em que a banca pode se reunir.</param>
    /// <param name="situacao">A situação mais restritiva entre as pessoas da sessão.</param>
    /// <param name="agora">O instante da consulta.</param>
    public AcoesDaSessao Acoes(IReadOnlyCollection<Guid> convocacoesQueJaParticiparam, PrimeiroDiaPermitido primeiroDia,
        SituacaoParaRemarcar situacao, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(convocacoesQueJaParticiparam);
        DateTimeOffset instante = EmUtc(agora);
        int comMaisUma = convocacoesQueJaParticiparam.Distinct().Count() + 1;
        DomainError? daSala = ConferenciaDaAgenda.Comporta(Forma, comMaisUma) ? null : SessaoDaBancaErrors.SalaDeOutraPessoa();
        return new(
            AcaoDaSessao.De(RecusaParaAlterarDados(instante)),
            AcaoDaSessao.DeRemarcacao(RecusaParaAlterarDados(instante) ?? RecusaParaRemarcarASessao(situacao), situacao),
            AcaoDaSessao.De(RecusaParaIncluirParticipantes(instante) ?? RecusaPeloPrimeiroDia(primeiroDia) ?? daSala),
            AcaoDaSessao.De(RecusaParaPassarParticipantes(instante)));
    }

    /// <summary>Se a sessão ficou antes do primeiro dia permitido, porque o envio foi prorrogado depois de ela ser marcada.</summary>
    public bool PrecisaRemarcar(PrimeiroDiaPermitido primeiroDia) => RecusaPeloPrimeiroDia(primeiroDia) is not null;

    /// <summary>Se a sessão já tem o início, o término e o local do pedido.</summary>
    internal bool JaEstaComo(SessaoPedida pedida) => pedida.Periodo == Periodo && string.Equals(pedida.Local, Local, StringComparison.Ordinal);

    internal bool MudouOPeriodo(SessaoPedida pedida) => pedida.Periodo.Completa && pedida.Periodo != Periodo;

    internal DomainError? RecusaPeloPrimeiroDia(PrimeiroDiaPermitido primeiroDia)
    {
        ArgumentNullException.ThrowIfNull(primeiroDia);
        return primeiroDia.Admite(IniciaEm) ? null : SessaoDaBancaErrors.AntesDoDiaPermitido(primeiroDia.Dia);
    }

    internal DomainError? RecusaParaAlterarDados(DateTimeOffset agora) => EstaEmAndamento(agora) ? SessaoDaBancaErrors.EmAndamento() : null;

    /// <summary>A recusa de mudar a data ou o horário quando alguém da sessão não pode ser remarcado.</summary>
    internal static DomainError? RecusaParaRemarcarASessao(SituacaoParaRemarcar situacao) =>
        situacao == SituacaoParaRemarcar.Impedida ? SessaoDaBancaErrors.RemarcacaoDaSessaoImpedida() : null;

    /// <summary>A recusa de marcar em outra sessão uma pessoa desta.</summary>
    internal DomainError? RecusaParaRemarcar(SituacaoParaRemarcar situacao, DateTimeOffset agora) =>
        situacao == SituacaoParaRemarcar.Impedida
            ? SessaoDaBancaErrors.RemarcacaoDaPessoaImpedida() : RecusaParaPassarParticipantes(agora);

    private IEnumerable<DomainError> RecusasParaRegistrarPresenca(bool resultadoPublicado, DateTimeOffset agora)
    {
        if (resultadoPublicado) yield return SessaoDaBancaErrors.ResultadoPublicado();
        if (Periodo.PosicaoDe(agora) == PosicaoNaJanela.Antes) yield return SessaoDaBancaErrors.AindaNaoComecou();
    }

    private DomainError? RecusaDeTodoRegistro(SituacaoDaSessaoNoRegistro situacao, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(situacao);
        return RecusasParaRegistrarPresenca(situacao.ResultadoPublicado, agora).FirstOrDefault()
            ?? (situacao.HaRegistroVigente ? null : RecusaDoRegistroNovo(situacao.PrimeiroDia));
    }

    private DomainError? RecusaDoRegistroNovo(PrimeiroDiaPermitido primeiroDia) =>
        PrecisaRemarcar(primeiroDia) ? SessaoDaBancaErrors.RegistroAntesDoDiaPermitido(primeiroDia.Dia) : null;

    // Antes do início, a recusa é a da sessão que não começou.
    private DomainError? RecusaDaFaltaNaTolerancia(int? minutos, DateTimeOffset agora) =>
        agora >= IniciaEm && agora < IniciaEm.AddMinutes(minutos ?? 0) ? SessaoDaBancaErrors.FaltaAntesDaTolerancia() : null;

    private DomainError? RecusaParaPassarParticipantes(DateTimeOffset agora) =>
        EstaEmAndamento(agora) ? SessaoDaBancaErrors.SessaoDeOrigemEmAndamento() : null;

    private DomainError? RecusaParaIncluirParticipantes(DateTimeOffset agora) =>
        Periodo.PosicaoDe(agora) == PosicaoNaJanela.Antes ? null : SessaoDaBancaErrors.JaComecouParaIncluir();

    private bool EstaEmAndamento(DateTimeOffset agora) => Periodo.PosicaoDe(agora) == PosicaoNaJanela.Dentro;

    private ParticipanteDaSessao[] CriarParticipacoes(IReadOnlyList<ParticipanteConferido> participantes,
        TextoSensivelCifrado? motivoDaRemarcacao, PessoaDaBanca? autor, DateTimeOffset instante)
    {
        foreach (SessaoAgendada origem in participantes.Select(participante => participante.SessaoDeOrigem).OfType<SessaoAgendada>().DistinctBy(sessao => sessao.Id))
        {
            origem.VersaoDaSessao++;
        }

        ParticipanteDaSessao[] criadas = [.. participantes.Select(participante => ParticipanteDaSessao.Incluir(sessaoId: Id, avaliacaoId: participante.AvaliacaoId,
            participacaoAnteriorId: participante.ParticipacaoAnteriorId, autor, instante,
            MotivoAGuardar(participante.ExigeMotivo, motivoDaRemarcacao)))];
        AvisarAsPessoas(criadas.Select(static criada => criada.Id), instante, ehAlteracao: false);
        return criadas;
    }

    // O motivo só fica com a remarcação que o exige, e ela não se grava sem ele.
    private static TextoSensivelCifrado? MotivoAGuardar(bool exigido, TextoSensivelCifrado? motivo)
    {
        if (!exigido)
        {
            return null;
        }

        return motivo ?? throw new InvalidOperationException("A remarcação que exige motivo precisa chegar com ele.");
    }

    private void AvisarAsPessoas(IEnumerable<Guid> participacoes, DateTimeOffset instante, bool ehAlteracao)
    {
        foreach (Guid participacaoId in participacoes)
        {
            AddDomainEvent(new SessaoDoParticipanteDefinidaEvent(participacaoId, NumeroDoAviso, ehAlteracao, instante));
        }
    }

    private static SessaoAgendada Nova(AgendamentoConferido conferido, PessoaDaBanca? autor) =>
        new()
        {
            ProcessoSeletivoId = conferido.Banca.ProcessoSeletivoId,
            BancaId = conferido.Banca.BancaId,
            ChamadaId = conferido.Banca.ChamadaId,
            VersaoConfiguracaoId = conferido.VersaoConfiguracaoId,
            Forma = conferido.Forma,
            VersaoDaSessao = 1,
            NumeroDoAviso = 1,
            AgendadaPorEmissor = autor?.Emissor,
            AgendadaPorContaId = autor?.ContaId,
            AgendadaEm = conferido.Instante,
        };

    private void Gravar(SessaoPedida pedida)
    {
        IniciaEm = pedida.Periodo.Inicio!.Value;
        TerminaEm = pedida.Periodo.Fim!.Value;
        Local = pedida.Local;
    }

    private static Result<T> Concluir<T>(IReadOnlyList<FieldError> recusasDoPedido, IEnumerable<FieldError> encontradas, Func<T> conferido)
    {
        ArgumentNullException.ThrowIfNull(recusasDoPedido);
        FieldError[] recusas = [.. recusasDoPedido, .. encontradas];
        return recusas.Length > 0 ? Result<T>.ValidationFailure(recusas) : Result<T>.Success(conferido());
    }

    private static RegrasDaChamada Lidas(RegrasDaChamada? regras) =>
        regras ?? throw new ArgumentNullException(nameof(regras), "Sem recusa no pedido, as regras da chamada precisam ter sido lidas.");

    private static SessaoPedida Completa(SessaoPedida pedida) =>
        pedida.Periodo.Completa ? pedida : throw new ArgumentException("O período incompleto precisa chegar com a recusa dele.", nameof(pedida));

    private void ExigirAMesmaSessao(Guid sessaoConferidaId, int versaoConferida)
    {
        if (sessaoConferidaId != Id || versaoConferida != VersaoDaSessao)
        {
            throw new InvalidOperationException("A conferência não foi feita sobre a sessão como ela está.");
        }
    }

    private static DateTimeOffset EmUtc(DateTimeOffset instante) => JanelaDeTempo.EmUtc(instante)!.Value;
}
