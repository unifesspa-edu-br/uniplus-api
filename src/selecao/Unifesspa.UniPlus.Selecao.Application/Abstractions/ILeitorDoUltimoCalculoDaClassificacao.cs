namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê a identificação do cálculo da classificação mais recente de um item do edital, sem as ofertas nem as inscrições dele. Não
/// autoriza: quem chama já decidiu a permissão antes de qualquer leitura (ADR-0078).
/// </summary>
public interface ILeitorDoUltimoCalculoDaClassificacao
{
    /// <returns>O cálculo de maior número no item e no ciclo, ou nulo quando nenhum foi registrado.</returns>
    Task<UltimoCalculoDaClassificacao?> LerAsync(OcorrenciaDoItemDoEdital item, CancellationToken cancellationToken = default);
}

/// <summary>O que identifica um cálculo registrado. Os resumos são dado pessoal: a representação em texto não os mostra.</summary>
/// <param name="ResumoDasEntradas">Igual ao de agora quando nada do que o cálculo leu mudou.</param>
/// <param name="ResumoDoResultado">Igual em dois cálculos com o mesmo resultado.</param>
/// <param name="VersaoDoCalculo">A versão da forma de calcular que o produziu.</param>
public sealed record UltimoCalculoDaClassificacao(
    Guid Id, int NumeroDoCalculo, Guid VersaoConfiguracaoId, SituacaoDoCalculo Situacao, string ResumoDasEntradas, string ResumoDoResultado,
    DateTimeOffset CalculadoEm, int VersaoDoCalculo)
{
    public override string ToString() => $"{nameof(UltimoCalculoDaClassificacao)} {{ {nameof(Id)} = {Id}, {nameof(NumeroDoCalculo)} = {NumeroDoCalculo} }}";
}
