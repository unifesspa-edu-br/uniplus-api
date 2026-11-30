namespace Unifesspa.UniPlus.Configuracao.Application.Queries.DadosCandidato;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;

/// <summary>
/// Leitura do catálogo de dados para a consulta pública: cada dado com os operadores que uma condição pode
/// usar sobre ele. Somente leitura; a Seleção lê o catálogo por outra porta.
/// </summary>
public interface IDadoCandidatoDoCatalogoReader
{
    /// <summary>Todos os dados do catálogo, ordenados por código.</summary>
    Task<IReadOnlyList<DadoDoCatalogoDto>> ListarAsync(CancellationToken cancellationToken = default);

    /// <summary>O dado de código informado, ou <see langword="null"/> quando o código não existe no catálogo.</summary>
    Task<DadoDoCatalogoDto?> ObterPorCodigoAsync(string codigo, CancellationToken cancellationToken = default);
}
