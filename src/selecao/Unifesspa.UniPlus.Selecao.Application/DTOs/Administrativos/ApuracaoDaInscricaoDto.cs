namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed record ApuracaoDaInscricaoDto(
    Guid InscricaoId,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Interno, Fonte = "selecao.inscricoes.numero_inscricao")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NumeroInscricao,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CodigoComRotulo<SugestaoDaHomologacao>? Sugestao,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<AlternativaDaApuracaoDto>? Alternativas,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CodigoComRotulo<CausaDaRecusaDaApuracao>? ApuracaoRecusada,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ParecerVigenteDaApuracaoDto? ParecerVigente);
