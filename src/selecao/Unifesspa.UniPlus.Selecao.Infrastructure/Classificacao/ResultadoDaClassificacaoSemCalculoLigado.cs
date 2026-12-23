namespace Unifesspa.UniPlus.Selecao.Infrastructure.Classificacao;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>O cálculo ligado à publicação ainda não existe: nenhum ato publicado tem resultado calculado a ler.</summary>
internal sealed class ResultadoDaClassificacaoSemCalculoLigado : IResultadoDaPessoaNaClassificacao
{
    public Task<ResultadoDaPessoaNaClassificacao?> ObterAsync(
        Guid processoSeletivoId, Guid ultimoAtoDaCadeiaId, Guid inscricaoId, CancellationToken cancellationToken) =>
        Task.FromResult<ResultadoDaPessoaNaClassificacao?>(null);
}
