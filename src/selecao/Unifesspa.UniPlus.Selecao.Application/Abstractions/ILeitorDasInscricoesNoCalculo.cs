namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê as inscrições de um cálculo com o mínimo para contar e filtrar: sem as notas, os cursos e as vagas. Não autoriza: quem chama
/// já decidiu a permissão antes de qualquer leitura (ADR-0078).
/// </summary>
public interface ILeitorDasInscricoesNoCalculo
{
    /// <param name="calculoId">O cálculo.</param>
    /// <param name="inscricaoId">A única inscrição a ler; nulo lê todas.</param>
    /// <param name="cancellationToken">Interrompe a leitura.</param>
    Task<IReadOnlyList<InscricaoComCausas>> ListarAsync(Guid calculoId, Guid? inscricaoId = null, CancellationToken cancellationToken = default);
}

/// <summary>O que o cálculo concluiu sobre uma inscrição e por que ela foi eliminada.</summary>
/// <param name="Causas">As mesmas de <see cref="SituacaoDaPessoaNoCalculo.Causas"/>; vazia para quem não foi eliminado em todos os cursos.</param>
public sealed record InscricaoComCausas(InscricaoNoCalculo Inscricao, IReadOnlySet<CausaDaEliminacao> Causas);
