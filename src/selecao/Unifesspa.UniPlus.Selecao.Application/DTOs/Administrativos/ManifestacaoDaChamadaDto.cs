namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>
/// Uma confirmação de interesse na lista da equipe que conduz a fase. Não traz o nome nem o CPF: a unidade da fase não alcança
/// esses dados de quem ela ainda não convocou (UNI-REQ-0336). Os demais campos saem pela permissão da sua classe de dado, e o
/// que a pessoa não pode ver não vem, sem indicação de que foi omitido (ADR-0153).
/// </summary>
/// <param name="Id">O identificador da confirmação, o mesmo do comprovante do candidato.</param>
/// <param name="NumeroInscricao">O número da inscrição que confirmou o interesse.</param>
/// <param name="Curso">O curso da lista de espera em que o candidato concorre; também não vem quando a inscrição tem duas opções e não indica em qual.</param>
/// <param name="ConfirmadaEm">A data e a hora em que o sistema registrou a confirmação.</param>
public sealed record ManifestacaoDaChamadaDto(
    Guid Id,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Interno, Fonte = "selecao.inscricoes.numero_inscricao")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? NumeroInscricao,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Publico, Fonte = "selecao.inscricoes.oferta_curso_id")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    CursoDaManifestacaoDto? Curso,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Interno, Fonte = "selecao.manifestacoes_de_interesse.confirmada_em")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    DateTimeOffset? ConfirmadaEm);
