namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <summary>Andamento das fases da versão publicada vigente.</summary>
public sealed record AndamentoFasesDto(int NumeroDaVersao, IReadOnlyList<AndamentoDaFaseDto> Fases);

/// <summary>Identidade e andamento de uma fase do cronograma.</summary>
public sealed record AndamentoDaFaseDto(string Chave, string TipoFaseCodigo, CodigoComRotulo<AndamentoDaFase> Andamento);
