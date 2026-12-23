namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CausasQueImpedemOCalculo;

/// <summary>O que a versão publicada declara e impede o cálculo da classificação.</summary>
/// <param name="Recusas">Todas as causas, na ordem em que são informadas.</param>
/// <param name="PermiteConferirAsInscricoes">
/// Verdadeiro também quando só falta a ordem de alocação que ofereça a 2ª opção antes de remanejar a vaga: a retificação pode trocá-la, e as
/// pendências das inscrições já podem ser resolvidas.
/// </param>
public sealed record ConfiguracaoConferidaParaOCalculo(IReadOnlyList<DomainError> Recusas, bool PermiteConferirAsInscricoes);

/// <summary>Confere, antes de ler qualquer inscrição, se a versão publicada permite calcular a classificação para um item do edital.</summary>
public static class ConferenciaDaConfiguracaoDoCalculo
{
    /// <param name="produtoId">O item do edital, na versão dada.</param>
    public static ConfiguracaoConferidaParaOCalculo Conferir(ConfiguracaoPublicada configuracao, Guid produtoId)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        bool local = CalculaNoSistema(configuracao);
        DomainError[] antes =
        [
            .. DoItem(configuracao, produtoId),
            .. DaClassificacaoImportada(configuracao),
            .. DoPreenchimento(configuracao.Vagas.Preenchimento),
            .. local ? DasRegras(configuracao) : [],
        ];
        DomainError[] daSegundaOpcao = local ? [.. DaSegundaOpcao(configuracao)] : [];
        DomainError[] daHomologacao = [.. DaHomologacao(configuracao)];
        return new([.. antes, .. daSegundaOpcao, .. daHomologacao], antes.Length + daHomologacao.Length == 0);
    }

    private static IEnumerable<DomainError> DaSegundaOpcao(ConfiguracaoPublicada configuracao) =>
        Se(!RegrasDoCalculoDaClassificacao.PreencheTodasAsOpcoes(configuracao.Avaliacao.Classificacao!.RegraOrdemAlocacao, configuracao.Vagas.OpcoesDeCurso), CalculoDaClassificacaoErrorCodes.RegraSemCalculo,
            "O sistema não calcula o que o edital declara na regra de ordem de alocação da classificação: não há cálculo para esta versão da regra em processo com duas opções de curso.");
}
