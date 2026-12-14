namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>Projeção de leitura de um item de conferência da banca.</summary>
/// <param name="Chave">Chave do item, única na banca.</param>
/// <param name="Texto">Texto do item.</param>
public sealed record ItemDeConferenciaDto(string Chave, string Texto);
