namespace Unifesspa.UniPlus.Selecao.Contracts;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>O que já se sabe do vínculo ativo de graduação dos convocados de uma chamada, para quem conduz a fase de outro módulo.</summary>
public interface IVinculoDosConvocados
{
    /// <summary>
    /// A situação de cada inscrição informada, pela versão do edital que a chamada fixou. Só lê o que está guardado, sem consultar o
    /// sistema acadêmico: quem ainda não tem resposta aparece como não verificado. Falha quando a versão não pode ser lida.
    /// </summary>
    Task<Result<IReadOnlyDictionary<Guid, SituacaoDoVinculoAtivo>>> LerAsync(
        Guid processoSeletivoId, Guid chamadaId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default);
}
