namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Itens aceitos na criação e códigos recusados na leitura.</summary>
public sealed record ItensDaCriacao(IReadOnlyList<DadoColetado> Aceitos, IReadOnlySet<string> Recusados)
{
    public static ItensDaCriacao Nenhum { get; } = new([], new HashSet<string>(StringComparer.Ordinal));
}
