namespace Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>A votação de um cadastro, como quem consulta pode vê-la. O que a pessoa não pode ver não vem na resposta.</summary>
public sealed record VotacaoDaAvaliacaoDto
{
    /// <summary>A votação atual ou, decidido o cadastro, a que o decidiu.</summary>
    public required int NumeroDaVotacao { get; init; }

    public required CodigoComRotulo<SituacaoDaVotacao> Situacao { get; init; }

    /// <summary>A votação anterior, que terminou sem decidir: sem a maioria ou a unanimidade que o edital exige.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? VotacaoAnteriorSemDecisao { get; init; }

    /// <summary>Se o último voto encerra a votação, sem pedido de quem conduz a banca.</summary>
    public required bool EncerraSozinha { get; init; }

    public required int VotosNecessarios { get; init; }

    public required int VotosRegistrados { get; init; }

    public required int Faltam { get; init; }

    /// <summary>Os lugares com voto da banca no momento da consulta, com quem vota por cada um.</summary>
    public required IReadOnlyList<LugarNaVotacaoDto> Lugares { get; init; }

    public required MinhaParticipacaoDto MinhaParticipacao { get; init; }

    /// <summary>O resultado e o placar; só depois da votação que decide o cadastro.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ApuracaoDaVotacaoDto? Apuracao { get; init; }

    /// <summary>
    /// As observações dos votos que contaram na votação que decidiu o cadastro, separadas por sentido; só para quem conduz a banca.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ObservacoesDosVotosDto? Observacoes { get; init; }

    public override string ToString() => nameof(VotacaoDaAvaliacaoDto);
}

/// <param name="LugarId">O lugar, que continua o mesmo quando muda quem o ocupa.</param>
/// <param name="Funcao">A função do voto do lugar.</param>
/// <param name="SouEu">Se é o lugar de quem consulta.</param>
/// <param name="Nome">O nome informado na designação; ausente quando ela não o tem.</param>
public sealed record LugarNaVotacaoDto(
    Guid LugarId,
    CodigoComRotulo<FuncaoNaBanca> Funcao,
    bool SouEu,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Nome)
{
    public override string ToString() => nameof(LugarNaVotacaoDto);
}

/// <summary>O resultado da votação que decidiu o cadastro.</summary>
/// <param name="Sentido">O sentido que venceu.</param>
/// <param name="FormaDoResultado">Como os votos chegaram ao sentido.</param>
/// <param name="Favoraveis">A quantidade de votos favoráveis.</param>
/// <param name="Desfavoraveis">A quantidade de votos desfavoráveis.</param>
public sealed record ApuracaoDaVotacaoDto(
    CodigoComRotulo<SentidoDoMotivo> Sentido, CodigoComRotulo<FormaDoResultado> FormaDoResultado, int Favoraveis, int Desfavoraveis)
{
    public override string ToString() => nameof(ApuracaoDaVotacaoDto);
}

/// <summary>As observações dos votos, separadas por sentido, sem autoria e em ordem do próprio texto.</summary>
/// <param name="Favoraveis">As observações dos votos favoráveis.</param>
/// <param name="Desfavoraveis">As observações dos votos desfavoráveis.</param>
public sealed record ObservacoesDosVotosDto(IReadOnlyList<string> Favoraveis, IReadOnlyList<string> Desfavoraveis)
{
    public override string ToString() => nameof(ObservacoesDosVotosDto);
}
