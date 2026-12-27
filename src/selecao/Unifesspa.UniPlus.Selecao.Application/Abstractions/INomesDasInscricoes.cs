namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>
/// Lê os nomes das inscrições em duas etapas: a leitura do banco, que não decifra nada, e a decifragem, que não usa o banco e pode
/// acontecer fora de transação. Não autoriza: quem chama já decidiu a permissão antes de qualquer leitura (ADR-0078).
/// </summary>
public interface INomesDasInscricoes
{
    /// <returns>O nome, o nome social e a preferência informados em cada inscrição, como estão gravados; quem não tem nenhum não aparece.</returns>
    Task<IReadOnlyList<NomeGravado>> LerGravadosAsync(IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default);

    /// <param name="lidos">O que <see cref="LerGravadosAsync"/> devolveu.</param>
    /// <returns>O nome de exibição por inscrição: o social, quando preferido, ou o civil. A inscrição sem nome não aparece.</returns>
    Task<IReadOnlyDictionary<Guid, string>> DecifrarAsync(IReadOnlyList<NomeGravado> lidos, CancellationToken cancellationToken = default);
}
