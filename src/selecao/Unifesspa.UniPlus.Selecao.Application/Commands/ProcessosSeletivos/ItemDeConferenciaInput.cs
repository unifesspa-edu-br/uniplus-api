namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

/// <summary>Um item que a banca de conferência verifica. A chave e o texto são conferidos pelo domínio, que acumula as recusas de todos os itens.</summary>
/// <param name="Chave">Chave do item, única na banca; ela mantém a identidade do item ao editar o texto ou reordenar.</param>
/// <param name="Texto">Texto do item, de até 500 caracteres.</param>
public sealed record ItemDeConferenciaInput(string? Chave, string? Texto);
