namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Unifesspa.UniPlus.Regras.Entradas;

/// <summary>Projeção de leitura de um item de conferência da banca.</summary>
/// <param name="Chave">Chave do item, única na banca.</param>
/// <param name="Condicoes">Ausente para item geral; lista vazia para nenhum candidato; alternativas para aplicação condicional.</param>
/// <param name="Texto">Texto do item.</param>
public sealed record ItemDeConferenciaDto(
    string Chave, string Texto, IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? Condicoes = null);
