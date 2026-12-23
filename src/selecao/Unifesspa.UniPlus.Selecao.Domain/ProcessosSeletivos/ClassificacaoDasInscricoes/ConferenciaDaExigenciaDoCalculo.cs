namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CausasQueImpedemOCalculo;

/// <summary>Confere se a publicação de um item do edital exige o cálculo da classificação ou pode sair sem ele.</summary>
public static class ConferenciaDaExigenciaDoCalculo
{
    /// <param name="produtoId">O item do edital, na versão dada.</param>
    /// <exception cref="ArgumentException">O item não está na versão publicada.</exception>
    /// <exception cref="InvalidOperationException">O item decide a classificação, e a versão publicada não a declara.</exception>
    public static ExigenciaDoCalculoNaPublicacao Conferir(ConfiguracaoPublicada configuracao, Guid produtoId)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        if (!EstaNaVersao(configuracao, produtoId))
            throw new ArgumentException("O item do edital não está na versão publicada.", nameof(produtoId));
        return DecideAClassificacao(configuracao, produtoId) ? DaClassificacao(configuracao) : new(false, []);
    }

    private static bool EstaNaVersao(ConfiguracaoPublicada configuracao, Guid produtoId) =>
        configuracao.Cronograma.CronogramaFases.Any(fase => fase.Produtos.Any(produto => produto.Id == produtoId))
        || configuracao.Avaliacao.Etapas.Any(etapa => etapa.Produtos.Any(produto => produto.Id == produtoId));

    // O que falta ou se contradiz recusa antes de tudo: a configuração errada nunca dispensa o cálculo.
    private static ExigenciaDoCalculoNaPublicacao DaClassificacao(ConfiguracaoPublicada configuracao)
    {
        if (configuracao.Avaliacao.Classificacao is null)
            throw new InvalidOperationException("A versão publicada não declara a classificação.");
        bool calculaNoSistema = CalculaNoSistema(configuracao);
        DomainError[] recusas =
        [
            .. DoPreenchimento(configuracao.Vagas.Preenchimento),
            .. calculaNoSistema ? DasRegrasQueSeContradizem(configuracao) : [],
        ];
        return new(recusas.Length == 0 && calculaNoSistema && !DasRegras(configuracao).Any() && !DaHomologacao(configuracao).Any(), recusas);
    }
}
