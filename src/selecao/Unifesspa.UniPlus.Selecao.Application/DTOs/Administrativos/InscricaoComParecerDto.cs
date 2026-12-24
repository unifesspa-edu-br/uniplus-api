namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Uma inscrição do cálculo, para a banca que avalia a classificação, com o nome e o resultado calculado em cada curso. Nunca traz o
/// CPF.
/// </summary>
/// <param name="Sentido">O sentido que o parecer terá: desfavorável só para quem foi eliminado em todos os cursos.</param>
/// <param name="GrupoDeCausas">Igual para as pessoas eliminadas pelas mesmas causas; nulo quando o sentido é favorável.</param>
/// <param name="Causas">Por que a pessoa foi eliminada; vazia quando o sentido é favorável.</param>
/// <param name="Cursos">Os cursos escolhidos, a 1ª opção antes da 2ª.</param>
/// <param name="Parecer">O último parecer da inscrição neste resultado, mesmo que não valha mais; nulo quando não há.</param>
public sealed record InscricaoComParecerDto(
    Guid InscricaoId,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Interno, Fonte = "selecao.inscricoes.numero_inscricao")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NumeroInscricao,
    CodigoComRotulo<SentidoDoMotivo> Sentido,
    string? GrupoDeCausas,
    IReadOnlyList<CausaDaEliminacaoDto> Causas,
    IReadOnlyList<CursoDaInscricaoAvaliadaDto> Cursos,
    ParecerDaInscricaoAvaliadaDto? Parecer)
{
    /// <summary>O nome social, quando a pessoa o preferiu. Não vem quando alguma versão publicada do processo não permite mostrá-lo.</summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Identificador)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Nome { get; init; }

    /// <summary>Sem o nome, as notas nem a modalidade, que não podem sair em registro nem em mensagem.</summary>
    public override string ToString() => $"{nameof(InscricaoComParecerDto)} {InscricaoId}";
}

/// <summary>O último parecer da inscrição, de qualquer banca que a tenha avaliado.</summary>
/// <param name="MotivoDeNaoValer">Nulo quando o parecer vale.</param>
/// <param name="TemTextoComplementar">Se há texto complementar, que vem na consulta de uma inscrição e não na lista.</param>
public sealed record ParecerDaInscricaoAvaliadaDto(
    Guid Id,
    CodigoComRotulo<SituacaoDoParecerNoCalculo> Situacao,
    CodigoComRotulo<MotivoDeOParecerNaoValer>? MotivoDeNaoValer,
    MotivoDoParecerDto Motivo,
    IReadOnlyList<string> ItensDescumpridos,
    bool TemTextoComplementar,
    DateTimeOffset DecididoEm,
    string? DecididoPorNome)
{
    /// <summary>Sem o nome de quem assinou.</summary>
    public override string ToString() => $"{nameof(ParecerDaInscricaoAvaliadaDto)} {Id}";
}

/// <summary>Um motivo que o edital oferece para o parecer.</summary>
/// <param name="Sentido">No parecer já dado, é o sentido dele, que pode ser outro no cálculo atual.</param>
public sealed record MotivoDoParecerDto(Guid MotivoId, string Codigo, string Descricao, CodigoComRotulo<SentidoDoMotivo> Sentido);

/// <summary>Só o que identifica a inscrição, para reunir as que recebem o mesmo parecer.</summary>
public sealed record IdentificadorDaInscricaoAvaliadaDto(
    Guid InscricaoId,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Interno, Fonte = "selecao.inscricoes.numero_inscricao")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NumeroInscricao);
