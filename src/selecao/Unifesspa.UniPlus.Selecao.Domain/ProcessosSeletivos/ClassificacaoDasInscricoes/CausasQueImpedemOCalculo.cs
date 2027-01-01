namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Classificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Cada causa que a versão publicada pode trazer e que impede o cálculo da classificação.</summary>
internal static class CausasQueImpedemOCalculo
{
    internal static bool DecideAClassificacao(ConfiguracaoPublicada configuracao, Guid produtoId) =>
        configuracao.Cronograma.CronogramaFases.Any(fase => fase.Produtos.Any(produto => produto.Id == produtoId && PublicacaoDoResultadoDaClassificacao.Decide(fase, produto)))
        || configuracao.Avaliacao.Etapas.Any(etapa => etapa.Produtos.Any(produto => produto.Id == produtoId && PublicacaoDoResultadoDaClassificacao.Decide(etapa, produto)));

    /// <summary>Se o edital declara a classificação e ela não é importada.</summary>
    internal static bool CalculaNoSistema(ConfiguracaoPublicada configuracao) =>
        configuracao.Avaliacao.Classificacao is { } classificacao && !ConferenciasDoCalculoDaNota.EhImportada(classificacao.RegraCalculo);

    internal static IEnumerable<DomainError> DoItem(ConfiguracaoPublicada configuracao, Guid? produtoId) => produtoId is { } item
        ? Se(!DecideAClassificacao(configuracao, item), CalculoDaClassificacaoErrorCodes.ItemSemDecisaoDeClassificacao,
            "Este item do edital não divulga o resultado da classificação. Escolha o resultado, preliminar ou definitivo, da fase ou etapa que decide a classificação.")
        : [ConferenciaDaConfiguracaoDoCalculo.EditalSemPublicacaoDoResultado];

    internal static IEnumerable<DomainError> DaClassificacaoImportada(ConfiguracaoPublicada configuracao) =>
        Se(!CalculaNoSistema(configuracao), CalculoDaClassificacaoErrorCodes.CalculoLocalNaoPrevisto,
            "O edital deste processo não prevê que o sistema calcule a classificação.");

    internal static IEnumerable<DomainError> DoPreenchimento(PreenchimentoDasVagas? preenchimento) => preenchimento switch
    {
        null => [RegrasDoPreenchimentoDasVagas.PreenchimentoNaoDeclarado()],
        { RegraDoMomento: null } => [RegrasDoPreenchimentoDasVagas.RegraDoMomentoNaoDeclarada()],
        _ => [],
    };

    internal static IEnumerable<DomainError> DasRegras(ConfiguracaoPublicada configuracao) => Citar(SemCalculo(configuracao));

    /// <summary>A ordem de alocação e o momento do remanejamento que se contradizem.</summary>
    internal static IEnumerable<DomainError> DasRegrasQueSeContradizem(ConfiguracaoPublicada configuracao) =>
        Citar(SemCalculo(configuracao).Where(static regra => regra.Motivo == MotivoDaFaltaDeCalculo.MomentoNaoCombina));

    internal static IEnumerable<DomainError> DaHomologacao(ConfiguracaoPublicada configuracao) =>
        Se(configuracao.Cronograma.TemHomologacaoDasInscricoes(), CalculoDaClassificacaoErrorCodes.HomologacaoDasInscricoesSemCalculo,
            "Este processo tem homologação das inscrições, e o sistema ainda não calcula a classificação a partir do resultado dela.");

    private static IReadOnlyList<RegraSemCalculo> SemCalculo(ConfiguracaoPublicada configuracao) =>
        RegrasDoCalculoDaClassificacao.SemCalculo(configuracao.Avaliacao, configuracao.Vagas);

    private static IEnumerable<DomainError> Citar(IEnumerable<RegraSemCalculo> regras) => regras.Select(static regra => new DomainError(
        CalculoDaClassificacaoErrorCodes.RegraSemCalculo, $"O sistema não calcula o que o edital declara {regra.Local}: {Motivo(regra.Motivo)}"));

    private static string Motivo(MotivoDaFaltaDeCalculo motivo) => motivo switch
    {
        MotivoDaFaltaDeCalculo.RegraDesconhecida => "não há cálculo para esta versão da regra.",
        MotivoDaFaltaDeCalculo.NotaNaoVemSoDoEnem => "só há cálculo quando a nota final vem de uma única etapa, a da nota do ENEM.",
        MotivoDaFaltaDeCalculo.EscalaDaNotaFinal => $"só há cálculo quando a nota final vai até {EscalaDaNotaDoEnem.Maxima.ToString("N0", CultureInfo.GetCultureInfo("pt-BR"))}, como a do ENEM.",
        MotivoDaFaltaDeCalculo.TetoDoAcrescimo => "não há regra que diga como aplicar o limite do acréscimo.",
        MotivoDaFaltaDeCalculo.ResultadoDaEtapaIndisponivel => "o sistema não recebe o resultado desta etapa.",
        MotivoDaFaltaDeCalculo.NotaDaEtapaComAcrescimo => "não há regra que diga se a nota da etapa é comparada com ou sem o acréscimo.",
        MotivoDaFaltaDeCalculo.MomentoNaoCombina => "ela não combina com a regra do momento do remanejamento.",
        _ => throw new ArgumentOutOfRangeException(nameof(motivo), motivo, "Motivo sem texto."),
    };

    internal static IEnumerable<DomainError> Se(bool condicao, string codigo, string mensagem) => condicao ? [new(codigo, mensagem)] : [];
}
