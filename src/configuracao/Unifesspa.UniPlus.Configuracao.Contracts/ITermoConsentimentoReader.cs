namespace Unifesspa.UniPlus.Configuracao.Contracts;

using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Leitura cross-módulo das versões promovidas do catálogo de termos de consentimento (UNI-REQ-0086):
/// o processo escolhe termo e versão, e congela o conteúdo da versão.
/// </summary>
public interface ITermoConsentimentoReader
{
    /// <summary>
    /// As versões pedidas, cada uma com o termo a que pertence. Versão inexistente, ou de termo
    /// removido do catálogo, não vem.
    /// </summary>
    Task<IReadOnlyList<VersaoTermoConsentimentoView>> ListarVersoesAsync(
        IReadOnlyCollection<Guid> versaoIds, CancellationToken cancellationToken);

    /// <summary>
    /// A versão do termo vivo de código <paramref name="codigo"/> com o número <paramref name="numero"/>. Código
    /// malformado, termo removido ou número inexistente não encontram nada.
    /// </summary>
    Task<VersaoTermoConsentimentoView?> ObterVersaoPorCodigoENumeroAsync(
        string codigo, int numero, CancellationToken cancellationToken);

    /// <summary>
    /// As versões dos termos vivos para vários pares de código e número, com uma consulta por número de versão distinto. Par
    /// inexistente, com código malformado ou de termo removido não volta; lista vazia não consulta o banco.
    /// </summary>
    Task<IReadOnlyList<VersaoTermoConsentimentoView>> ListarVersoesPorCodigoENumeroAsync(
        IReadOnlyCollection<(string Codigo, int Numero)> pares, CancellationToken cancellationToken);
}

/// <summary>
/// Uma versão promovida de termo, imutável: código e nome do termo, número da versão, texto, base legal, forma de aceite e o hash do conteúdo.
/// </summary>
public sealed record VersaoTermoConsentimentoView(
    Guid TermoId,
    Guid VersaoId,
    string Codigo,
    int Numero,
    string Nome,
    string Texto,
    string BaseLegal,
    FormaAceite FormaAceite,
    string Hash);
