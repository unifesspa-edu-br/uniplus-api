namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// O bloqueio pelo identificador único do processo seletivo, que antes da primeira publicação é o do rascunho. A ordem dos
/// bloqueios é sempre a do rascunho, depois a do processo publicado e, por último, a da linha do arquivo.
/// </summary>
public sealed class BloqueioDoProcessoSeletivo(
    IRascunhoDeProcessoSeletivoRepository rascunhos, IProcessoSeletivoRepository processos)
{
    /// <summary>
    /// Serve a quem confirma um arquivo que depende de o processo existir: bloqueia em modo compartilhado o rascunho e depois o
    /// processo publicado, o que existir. Devolve se um dos dois existe.
    /// </summary>
    public async Task<bool> BloquearCompartilhadoSeExisteAsync(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        bool temRascunho = await rascunhos.BloquearCompartilhadoAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        await processos.TravarParaLeituraAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        return temRascunho || await processos.ExisteAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Bloqueia para escrita o rascunho e o processo publicado, o que existir.</summary>
    public async Task BloquearExclusivoAsync(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        await rascunhos.ObterParaMutacaoAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        await processos.TravarAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
    }
}
