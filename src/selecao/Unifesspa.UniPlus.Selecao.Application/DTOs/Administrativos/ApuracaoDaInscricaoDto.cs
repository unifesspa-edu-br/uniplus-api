namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.Text.Json.Serialization;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

public sealed record ApuracaoDaInscricaoDto(
    [property: ProtegidoComo(ClassificacaoDeProtecao.Publico, Fonte = "selecao.inscricoes.id")] Guid InscricaoId,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Interno, Fonte = "selecao.inscricoes.numero_inscricao")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NumeroInscricao,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Publico, Fonte = "selecao.apuracao.sugestao")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CodigoComRotulo<SugestaoDaApuracao>? Sugestao,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Publico, Fonte = "selecao.apuracao.alternativas")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<AlternativaDaApuracaoDto>? Alternativas,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Publico, Fonte = "selecao.apuracao.recusa")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CodigoComRotulo<CausaDaRecusaDaApuracao>? ApuracaoRecusada);
