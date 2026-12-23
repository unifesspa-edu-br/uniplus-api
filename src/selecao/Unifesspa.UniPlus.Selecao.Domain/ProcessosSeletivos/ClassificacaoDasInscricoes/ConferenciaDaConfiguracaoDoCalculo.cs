namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Classificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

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
        bool local = configuracao.Avaliacao.Classificacao is { } classificacao && !ConferenciasDoCalculoDaNota.EhImportada(classificacao.RegraCalculo);
        DomainError[] antes =
        [
            .. Se(!DecideAClassificacao(configuracao, produtoId), CalculoDaClassificacaoErrorCodes.ItemSemDecisaoDeClassificacao,
                "Este item do edital não divulga o resultado da classificação. Escolha o resultado, preliminar ou definitivo, da fase ou etapa que decide a classificação."),
            .. Se(!local, CalculoDaClassificacaoErrorCodes.CalculoLocalNaoPrevisto,
                "O edital deste processo não prevê que o sistema calcule a classificação."),
            .. DoPreenchimento(configuracao.Vagas.Preenchimento),
            .. local ? DasRegras(configuracao) : [],
        ];
        DomainError[] daSegundaOpcao = local ? [.. DaSegundaOpcao(configuracao)] : [];
        DomainError[] daHomologacao = [.. DaHomologacao(configuracao)];
        return new([.. antes, .. daSegundaOpcao, .. daHomologacao], antes.Length + daHomologacao.Length == 0);
    }

    private static bool DecideAClassificacao(ConfiguracaoPublicada configuracao, Guid produtoId) =>
        configuracao.Cronograma.CronogramaFases.Any(fase => fase.Produtos.Any(produto => produto.Id == produtoId && PublicacaoDoResultadoDaClassificacao.Decide(fase, produto)))
        || configuracao.Avaliacao.Etapas.Any(etapa => etapa.Produtos.Any(produto => produto.Id == produtoId && PublicacaoDoResultadoDaClassificacao.Decide(etapa, produto)));

    private static IEnumerable<DomainError> DoPreenchimento(PreenchimentoDasVagas? preenchimento) => preenchimento switch
    {
        null => [RegrasDoPreenchimentoDasVagas.PreenchimentoNaoDeclarado()],
        { RegraDoMomento: null } => [RegrasDoPreenchimentoDasVagas.RegraDoMomentoNaoDeclarada()],
        _ => [],
    };

    private static IEnumerable<DomainError> DasRegras(ConfiguracaoPublicada configuracao) =>
        RegrasDoCalculoDaClassificacao.SemCalculo(configuracao.Avaliacao, configuracao.Vagas).Select(static regra => new DomainError(
            CalculoDaClassificacaoErrorCodes.RegraSemCalculo, $"O sistema não calcula o que o edital declara {regra.Local}: {Motivo(regra.Motivo)}"));

    private static IEnumerable<DomainError> DaSegundaOpcao(ConfiguracaoPublicada configuracao) =>
        Se(!RegrasDoCalculoDaClassificacao.PreencheTodasAsOpcoes(configuracao.Avaliacao.Classificacao!.RegraOrdemAlocacao, configuracao.Vagas.OpcoesDeCurso), CalculoDaClassificacaoErrorCodes.RegraSemCalculo,
            "O sistema não calcula o que o edital declara na regra de ordem de alocação da classificação: não há cálculo para esta versão da regra em processo com duas opções de curso.");

    private static IEnumerable<DomainError> DaHomologacao(ConfiguracaoPublicada configuracao) =>
        Se(configuracao.Cronograma.CronogramaFases.Any(static fase => fase.RegraDeHomologacao is not null), CalculoDaClassificacaoErrorCodes.HomologacaoDasInscricoesSemCalculo,
            "Este processo tem homologação das inscrições, e o sistema ainda não calcula a classificação a partir do resultado dela.");

    private static string Motivo(MotivoDaFaltaDeCalculo motivo) => motivo switch
    {
        MotivoDaFaltaDeCalculo.RegraDesconhecida => "não há cálculo para esta versão da regra.",
        MotivoDaFaltaDeCalculo.NotaNaoVemSoDoEnem => "só há cálculo quando a nota final vem de uma única etapa, a da nota do ENEM.",
        MotivoDaFaltaDeCalculo.EscalaDaNotaFinal => "só há cálculo quando a nota final vai até 1.000, como a do ENEM.",
        MotivoDaFaltaDeCalculo.TetoDoAcrescimo => "não há regra que diga como aplicar o limite do acréscimo.",
        MotivoDaFaltaDeCalculo.ResultadoDaEtapaIndisponivel => "o sistema não recebe o resultado desta etapa.",
        MotivoDaFaltaDeCalculo.NotaDaEtapaComAcrescimo => "não há regra que diga se a nota da etapa é comparada com ou sem o acréscimo.",
        MotivoDaFaltaDeCalculo.MomentoNaoCombina => "ela não combina com a regra do momento do remanejamento.",
        _ => throw new ArgumentOutOfRangeException(nameof(motivo), motivo, "Motivo sem texto."),
    };

    private static IEnumerable<DomainError> Se(bool condicao, string codigo, string mensagem) => condicao ? [new(codigo, mensagem)] : [];
}
