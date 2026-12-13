namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using System.ComponentModel;

/// <summary>Um item que a banca de conferência verifica. A chave e o texto são conferidos pelo domínio, que acumula as recusas de todos os itens.</summary>
/// <param name="Chave">Chave do item, única na banca; ela mantém a identidade do item ao editar o texto ou reordenar.</param>
/// <param name="Texto">Texto do item, de até 500 caracteres.</param>
public sealed record ItemDeConferenciaInput(string? Chave, string? Texto)
{
    /// <summary>
    /// Códigos das modalidades da convocação a que o item se aplica; só as que a própria banca atende. Ausente, o item vale para todas
    /// as que a banca atende; lista vazia declara nenhuma modalidade. Na substituição integral, omitir a lista a retira.
    /// </summary>
    [Description("Códigos das modalidades da convocação a que o item se aplica, entre as que a banca atende. Omitir retira a declaração e o item vale para toda a banca; lista vazia declara nenhuma modalidade (diferente de omitir).")]
    public IReadOnlyList<string>? ModalidadesDaConvocacao { get; init; }
}
