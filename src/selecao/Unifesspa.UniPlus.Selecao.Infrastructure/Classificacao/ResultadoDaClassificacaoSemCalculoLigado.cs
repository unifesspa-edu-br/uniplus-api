namespace Unifesspa.UniPlus.Selecao.Infrastructure.Classificacao;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Sem cálculo ligado à publicação, a resposta sai sem situação.</summary>
internal sealed class ResultadoDaClassificacaoSemCalculoLigado : IResultadoDaPessoaNaClassificacao
{
    public Task<ResultadoDaPessoaNaClassificacao?> ObterAsync(
        Guid processoSeletivoId, Guid ultimoAtoDaCadeiaId, Guid inscricaoId, CancellationToken cancellationToken) =>
        Task.FromResult<ResultadoDaPessoaNaClassificacao?>(null);
}
