namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Domain.Enums;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;

/// <summary>O que se sabe do vínculo ativo de graduação da pessoa convocada, sem curso, matrícula nem CPF.</summary>
/// <param name="Situacao">
/// <c>NAO_SE_APLICA</c> — nenhum documento depende do vínculo —, <c>PENDENTE</c> — o sistema acadêmico ainda não respondeu —,
/// <c>COM_VINCULO</c> ou <c>SEM_VINCULO</c>.
/// </param>
/// <param name="ConsultadaEm">Quando o sistema acadêmico respondeu; nulo quando não se aplica ou ainda não respondeu.</param>
/// <param name="PodeVerificar">Se a pessoa pode pedir a verificação: só enquanto está pendente e o prazo de envio está aberto.</param>
public sealed record ConsultaDeVinculoDto(
    CodigoComRotulo<SituacaoDoVinculoAtivo> Situacao, DateTimeOffset? ConsultadaEm, bool PodeVerificar);
