namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Domain.Enums;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;

/// <summary>Projeção da forma da sessão da banca: <paramref name="Local"/> na presencial, <paramref name="EnderecoInstitucional"/> na videoconferência.</summary>
public sealed record SessaoDaBancaDto(CodigoComRotulo<FormaDaSessao> Forma, string? Local, string? EnderecoInstitucional);

/// <summary>Projeção da declaração de participação da banca.</summary>
public sealed record DeclaracaoDeParticipacaoDto(LiberacaoDaDeclaracaoDto? Liberacao);

/// <summary>Projeção do momento em que a declaração de participação é liberada.</summary>
public sealed record LiberacaoDaDeclaracaoDto(DateTimeOffset Data);
