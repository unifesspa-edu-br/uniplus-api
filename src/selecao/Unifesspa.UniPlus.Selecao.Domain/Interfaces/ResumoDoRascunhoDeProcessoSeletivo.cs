namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;

/// <summary>Dados do rascunho necessários à listagem.</summary>
public sealed class ResumoDoRascunhoDeProcessoSeletivo : IIdentificavel
{
    public Guid Id { get; init; }
    public string? Nome { get; init; }
    public Guid UnidadeAdministradoraOrigemId { get; init; }
    public int Revisao { get; init; }
    public DateTimeOffset UltimaGravacaoEm { get; init; }
}
