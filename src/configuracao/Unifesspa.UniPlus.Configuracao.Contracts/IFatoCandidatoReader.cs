namespace Unifesspa.UniPlus.Configuracao.Contracts;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Leitor cross-módulo do catálogo <c>dados_do_candidato</c> (ADR-0056, ADR-0111).
/// Expõe o vocabulário fechado de fatos do candidato para consumo por outros
/// bounded contexts (ex.: o validador de predicado de desempate e o gatilho de
/// exigência documental do Módulo Seleção) sem acesso direto ao banco de
/// Configuração. Somente leitura.
/// </summary>
public interface IFatoCandidatoReader
{
    /// <summary>
    /// Lista todos os fatos do catálogo, ordenados por <c>Codigo</c> ascendente para
    /// determinismo cross-cliente.
    /// </summary>
    Task<IReadOnlyList<FatoCandidatoView>> ListarAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolve um fato pela sua <b>chave natural</b> — o consumidor tem o código
    /// embutido no predicado, nunca um <see cref="Guid"/>. Retorna
    /// <see langword="null"/> se o código não existir no vocabulário.
    /// </summary>
    Task<FatoCandidatoView?> ObterPorCodigoAsync(
        string codigo,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// A quantidade de valores (um ou vários) de cada dado pedido, por código, lida do catálogo: de onde a Seleção tira o
    /// sentido do rótulo do operador nas respostas do processo em rascunho. Só os dados que existem no catálogo vêm no
    /// resultado.
    /// </summary>
    Task<IReadOnlyDictionary<string, QuantidadeDeValores>> ListarQuantidadesPorCodigoAsync(
        IReadOnlyCollection<string> codigos,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// As regras padrão de cada derivado por regra do catálogo que as tem, por código do fato: o
    /// ponto de partida que o processo copia ao aplicar um modelo de formulário (ADR-0136).
    /// </summary>
    Task<IReadOnlyDictionary<string, IReadOnlyList<RegraDerivacao>>> ListarRegrasPadraoAsync(
        CancellationToken cancellationToken = default);
}
