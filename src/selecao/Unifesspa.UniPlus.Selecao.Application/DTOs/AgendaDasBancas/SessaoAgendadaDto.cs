namespace Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Uma sessão que a banca marcou com pessoas convocadas de uma chamada.</summary>
public sealed record SessaoAgendadaDto
{
    /// <summary>O identificador da sessão.</summary>
    public required Guid Id { get; init; }

    /// <summary>A chamada das pessoas convocadas.</summary>
    public required Guid ChamadaId { get; init; }

    /// <summary>A versão da sessão, que quem altera informa em <c>If-Match</c>, entre aspas.</summary>
    public required int VersaoDaSessao { get; init; }

    /// <summary>Verdadeiro quando o Uni+ escolheu a banca e o horário; falso quando uma pessoa da unidade marcou ou remarcou o horário.</summary>
    public required bool MarcadaPeloSistema { get; init; }

    /// <summary>O início da sessão.</summary>
    public required DateTimeOffset Inicio { get; init; }

    /// <summary>O término da sessão.</summary>
    public required DateTimeOffset Termino { get; init; }

    /// <summary>A forma da sessão, que a banca declara no edital da chamada.</summary>
    public required CodigoComRotulo<FormaDaSessao> Forma { get; init; }

    /// <summary>O local; só vem na sessão presencial.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Local { get; init; }

    /// <summary>Se o link da entrevista já foi informado; só vem na videoconferência.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? LinkDaEntrevistaInformado { get; init; }

    /// <summary>Se o link da sala em que só a banca se reúne já foi informado; só vem na videoconferência.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? LinkDaDiscussaoInformado { get; init; }

    /// <summary>A situação da sala da entrevista; só vem na videoconferência com salas registradas e integração ligada.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CodigoComRotulo<SituacaoDaSala>? SalaDaEntrevista { get; init; }

    /// <summary>A situação da sala em que só a banca se reúne; só vem na videoconferência com salas registradas e integração ligada.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CodigoComRotulo<SituacaoDaSala>? SalaDaDiscussao { get; init; }

    /// <summary>A situação dos convites da entrevista, quando a sala está pronta.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CodigoComRotulo<SituacaoDosConvites>? ConvitesDaEntrevista { get; init; }

    /// <summary>A situação dos convites da discussão, quando a sala está pronta.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CodigoComRotulo<SituacaoDosConvites>? ConvitesDaDiscussao { get; init; }

    /// <summary>Se a sessão ficou antes do primeiro dia permitido, porque o envio dos documentos foi prorrogado depois de ela ser marcada.</summary>
    public required bool PrecisaRemarcar { get; init; }

    /// <summary>As pessoas que estão na sessão; vazia quando todas passaram para outras.</summary>
    public required IReadOnlyList<ParticipanteDaSessaoDto> Participantes { get; init; }

    /// <summary>O que se pode fazer agora com a sessão; só vem para quem a pode alterar, por conduzir a banca ou pela unidade, e não vem na banca encerrada.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AcoesDaSessaoDto? Acoes { get; init; }

    /// <summary>Registrar ou corrigir agora a presença das pessoas; só vem para quem conduz a banca, e não vem na banca encerrada.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AcaoDaSessaoDto? RegistrarPresenca { get; init; }

    /// <summary>
    /// Registrar agora a falta, o que também espera a tolerância de atraso; só vem para quem conduz a banca, e não vem na banca encerrada.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AcaoDaSessaoDto? RegistrarFalta { get; init; }

    /// <summary>Quanto se espera pela pessoa convocada, como valia quando a sessão foi marcada; só vem quando a unidade tinha informado.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ToleranciaDeAtrasoDaPessoaCandidataEmMinutos { get; init; }
}

/// <param name="ParticipacaoId">A participação, que quem passa a pessoa para outra sessão informa.</param>
/// <param name="ConvocacaoId">A convocação da pessoa.</param>
/// <param name="NumeroInscricao">O número da inscrição da pessoa.</param>
/// <param name="Nome">O nome de exibição da pessoa, o social quando ela o prefere.</param>
public sealed record ParticipanteDaSessaoDto(
    Guid ParticipacaoId,
    Guid ConvocacaoId,
    string NumeroInscricao,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Nome)
{
    /// <summary>O Gmail enviado para o convite.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Gmail { get; init; }

    /// <summary>Se o Gmail enviado foi confirmado.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? GmailConfirmado { get; init; }

    /// <summary>O curso da oferta da convocação.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Curso { get; init; }

    /// <summary>A cidade do local da oferta.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CidadeDoLocalDeOferta { get; init; }

    /// <summary>A modalidade da convocação.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ModalidadeNaAnaliseDto? Modalidade { get; init; }

    /// <summary>Os tipos de deficiência declarados.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<TipoDeDeficienciaNaAnaliseDto>? Deficiencias { get; init; }

    /// <summary>Se a pessoa compareceu ou faltou; só vem para quem conduz a banca, depois de registrado.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PresencaNaSessaoDto? Presenca { get; init; }

    /// <summary>Marcar agora esta pessoa em outra sessão; só vem para quem pode agendar, e não vem na banca encerrada.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AcaoDeRemarcarDto? Remarcar { get; init; }

    // A impressão padrão do registro não mostra o número, o nome nem a presença.
    public override string ToString() => nameof(ParticipanteDaSessaoDto);
}

/// <param name="AlterarDados">Mudar o início, o término e o local.</param>
/// <param name="AlterarHorario">Mudar o início ou o término da sessão.</param>
/// <param name="IncluirParticipantes">Incluir uma pessoa que nunca esteve na sessão.</param>
/// <param name="PassarParticipantes">Passar alguém desta sessão para outra, só pelo momento dela; <c>remarcar</c> responde por pessoa.</param>
public sealed record AcoesDaSessaoDto(
    AcaoDaSessaoDto AlterarDados,
    AcaoDeRemarcarDto AlterarHorario,
    AcaoDaSessaoDto IncluirParticipantes,
    AcaoDaSessaoDto PassarParticipantes)
{
    /// <summary>Tentar novamente a criação das salas ou o envio dos convites pendentes.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AcaoDaSessaoDto? TentarSalasDeNovo { get; init; }

    /// <summary>Informar à mão o link da entrevista; só vem na videoconferência, para quem conduz a banca.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AcaoDaSessaoDto? InformarLinkDaEntrevista { get; init; }

    /// <summary>Informar à mão o link da sala em que só a banca se reúne; só vem na videoconferência, para quem conduz a banca.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AcaoDaSessaoDto? InformarLinkDaDiscussao { get; init; }
}

/// <param name="Permitida">Se a ação é permitida agora.</param>
/// <param name="Motivo">Por que não é permitida, em texto pronto para a tela; só vem quando não é.</param>
public sealed record AcaoDaSessaoDto(bool Permitida, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Motivo);

/// <param name="Permitida">Se a ação é permitida agora.</param>
/// <param name="Motivo">Por que não é permitida, em texto pronto para a tela; só vem quando não é.</param>
/// <param name="ExigeMotivoDaRemarcacao">Se o pedido precisa trazer <c>motivoDaRemarcacao</c>; falso quando a ação não é permitida.</param>
public sealed record AcaoDeRemarcarDto(
    bool Permitida,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Motivo,
    bool ExigeMotivoDaRemarcacao);
