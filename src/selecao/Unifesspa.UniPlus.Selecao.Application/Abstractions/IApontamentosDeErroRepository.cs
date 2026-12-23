namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Consulta e registra os erros apontados nos cálculos da classificação, que nunca são alterados nem removidos. Não autoriza: quem chama já
/// decidiu a permissão antes de qualquer leitura (ADR-0078).
/// </summary>
public interface IApontamentosDeErroRepository
{
    /// <summary>Quantos apontamentos do cálculo não foram encerrados.</summary>
    Task<int> ContarSemEncerramentoAsync(Guid calculoId, CancellationToken ct);

    /// <summary>Os apontamentos sem encerramento do cálculo sobre o mesmo alvo, de qualquer banca.</summary>
    /// <param name="pessoa">Nula para os apontamentos sobre o cálculo inteiro.</param>
    Task<IReadOnlyList<ErroApontadoNoCalculo>> ListarSemEncerramentoAsync(Guid calculoId, PessoaNoCurso? pessoa, CancellationToken ct);

    /// <summary>Adiciona o apontamento à transação atual.</summary>
    void Adicionar(ErroApontadoNoCalculo apontamento);
}
