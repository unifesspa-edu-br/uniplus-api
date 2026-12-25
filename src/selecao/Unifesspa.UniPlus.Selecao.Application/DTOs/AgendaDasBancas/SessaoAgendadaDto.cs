namespace Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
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

    /// <summary>Se a sessão ficou antes do primeiro dia permitido, porque o envio dos documentos foi prorrogado depois de ela ser marcada.</summary>
    public required bool PrecisaRemarcar { get; init; }

    /// <summary>As pessoas que estão na sessão; vazia quando todas passaram para outras.</summary>
    public required IReadOnlyList<ParticipanteDaSessaoDto> Participantes { get; init; }

    /// <summary>O que se pode fazer agora com a sessão; só vem para quem a pode alterar, por conduzir a banca ou pela unidade, e não vem na banca encerrada.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AcoesDaSessaoDto? Acoes { get; init; }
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
    // A impressão padrão do registro não mostra o número nem o nome.
    public override string ToString() => nameof(ParticipanteDaSessaoDto);
}

/// <param name="AlterarDados">Mudar o início, o término e o local.</param>
/// <param name="IncluirParticipantes">Incluir uma pessoa que nunca esteve na sessão.</param>
/// <param name="PassarParticipantes">Passar alguém desta sessão para outra.</param>
public sealed record AcoesDaSessaoDto(
    AcaoDaSessaoDto AlterarDados,
    AcaoDaSessaoDto IncluirParticipantes,
    AcaoDaSessaoDto PassarParticipantes)
{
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
