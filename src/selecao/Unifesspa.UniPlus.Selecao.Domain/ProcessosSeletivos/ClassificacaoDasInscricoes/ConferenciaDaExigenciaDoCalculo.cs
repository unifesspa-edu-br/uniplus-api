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
        return DecideAClassificacao(configuracao, produtoId) ? DaClassificacao(configuracao) : new ItemSemExigenciaDeCalculo();
    }

    private static bool EstaNaVersao(ConfiguracaoPublicada configuracao, Guid produtoId) =>
        configuracao.Cronograma.CronogramaFases.Any(fase => fase.Produtos.Any(produto => produto.Id == produtoId))
        || configuracao.Avaliacao.Etapas.Any(etapa => etapa.Produtos.Any(produto => produto.Id == produtoId));

    // A falta de como preencher as vagas vem antes de tudo: não se publica sem cálculo o que ainda falta configurar.
    private static ExigenciaDoCalculoNaPublicacao DaClassificacao(ConfiguracaoPublicada configuracao)
    {
        if (configuracao.Avaliacao.Classificacao is null)
            throw new InvalidOperationException("A versão publicada não declara a classificação.");
        DomainError[] recusas = [.. DoPreenchimento(configuracao.Vagas.Preenchimento)];
        return recusas.Length > 0 ? new ConfiguracaoIncompletaParaPublicar(recusas) : ComAVersaoCompleta(configuracao);
    }

    private static ExigenciaDoCalculoNaPublicacao ComAVersaoCompleta(ConfiguracaoPublicada configuracao)
    {
        DomainError[] causas =
        [
            .. DaClassificacaoImportada(configuracao),
            .. CalculaNoSistema(configuracao) ? DasRegras(configuracao) : [],
            .. DaHomologacao(configuracao),
        ];
        return causas.Length > 0 ? new ResultadoSemCalculoNoSistema(causas) : new CalculoExigido();
    }
}
