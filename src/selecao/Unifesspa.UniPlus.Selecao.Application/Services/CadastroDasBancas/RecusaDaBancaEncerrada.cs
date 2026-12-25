namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Diz se a banca já foi encerrada e, por isso, não aceita mudança na composição, devolução de cadastro nem marcação ou alteração de
/// sessões. A gravação lê com a banca bloqueada; a consulta lê sem bloqueio, para avisar antes.
/// </summary>
internal static class RecusaDaBancaEncerrada
{
    /// <summary>A recusa quando a banca está encerrada; nula quando não está.</summary>
    internal static async Task<DomainError?> LerAsync(
        ICadastroDaBancaRepository cadastros, Guid processoId, Guid bancaId, CancellationToken cancellationToken)
    {
        IReadOnlySet<Guid> encerradas = await cadastros
            .ListarEncerradasAsync(processoId, [bancaId], cancellationToken).ConfigureAwait(false);
        return encerradas.Contains(bancaId) ? CadastroDaBancaErrors.BancaEncerrada() : null;
    }
}
