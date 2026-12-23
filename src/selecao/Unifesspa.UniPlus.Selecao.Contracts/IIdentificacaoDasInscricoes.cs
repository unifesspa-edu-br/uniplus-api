namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Nome e CPF mascarado das pessoas inscritas num processo, para outro módulo. A leitura decifra o dado e não decide o
/// acesso: quem chama só lê o que já decidiu e registrou que a pessoa pode ver (ADR-0153).
/// </summary>
public interface IIdentificacaoDasInscricoes
{
    /// <summary>
    /// O nome de exibição de cada inscrição, o social quando a pessoa o prefere (ADR-0082), sem indicar qual dos dois é. A
    /// inscrição que não é do processo, ou que não tem nome, não aparece.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> LerNomesAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default);

    /// <summary>O CPF de cada inscrição, já no padrão <c>***.999.999-**</c>. A inscrição que não é do processo não aparece.</summary>
    Task<IReadOnlyDictionary<Guid, string>> LerCpfsMascaradosAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default);
}
