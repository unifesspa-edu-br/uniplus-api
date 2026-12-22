namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using System.Collections.Frozen;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere se há cálculo para tudo o que a versão publicada declara sobre a classificação.</summary>
public static class RegrasDoCalculoDaClassificacao
{
    private const decimal EscalaDoEnem = 1000m;

    // Cada regra é escrita aqui com a versão, para que uma versão nova pare o cálculo até alguém conferir que ela tem o mesmo sentido.
    private static readonly FrozenSet<(string Codigo, string Versao)> RegrasDaNota = new[]
    {
        (RegraDeCalculoDaNota.MediaPonderada.Codigo(), VersoesDasRegrasDoCatalogo.Primeira),
        (RegraDeArredondamentoDaNota.Truncar.Codigo(), VersoesDasRegrasDoCatalogo.Primeira),
        (RegraDeArredondamentoDaNota.ArredondarAPartirDeCinco.Codigo(), VersoesDasRegrasDoCatalogo.Primeira),
        (RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), VersoesDasRegrasDoCatalogo.Primeira),
    }.ToFrozenSet();

    /// <summary>
    /// Todas as regras sem cálculo, com o motivo. O número de opções de curso não entra: quem calcula consulta <see cref="PreencheTodasAsOpcoes"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">A versão publicada não declara a classificação.</exception>
    public static IReadOnlyList<RegraSemCalculo> SemCalculo(AvaliacaoDeclarada avaliacao, VagasDeclaradas vagas)
    {
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentNullException.ThrowIfNull(vagas);
        ConfiguracaoClassificacao classificacao = avaliacao.Classificacao
            ?? throw new InvalidOperationException("A versão publicada não declara a classificação.");
        Guid? etapaId = EtapaDoEnem(avaliacao)?.Id;
        return
        [
            .. DaNota(classificacao, etapaId),
            .. DoAcrescimo(vagas.Fada),
            .. classificacao.RegrasEliminacao.SelectMany(regra => DaEliminacao(regra, etapaId, vagas.Fada)),
            .. avaliacao.CriteriosDesempate.OrderBy(static criterio => criterio.Ordem).SelectMany(criterio => DoDesempate(criterio, etapaId, vagas.Fada)),
            .. DoPreenchimento(vagas.Preenchimento),
        ];
    }

    /// <summary>Se o cálculo preenche as vagas por todas as opções de curso do processo: hoje, só quando há uma única opção.</summary>
    public static bool PreencheTodasAsOpcoes(OpcoesDeCursoDoProcesso opcoes)
    {
        ArgumentNullException.ThrowIfNull(opcoes);
        return opcoes.Numero == 1;
    }

    /// <summary>A etapa do ENEM quando é a única com nota no processo; nula nos demais casos.</summary>
    internal static EtapaProcesso? EtapaDoEnem(AvaliacaoDeclarada avaliacao) =>
        avaliacao.Etapas.Where(static etapa => etapa.ComponeNota).ToList() is [{ DeclaraNotaDoEnem: true } unica] ? unica : null;

    private static IEnumerable<RegraSemCalculo> DaNota(ConfiguracaoClassificacao classificacao, Guid? etapaId)
    {
        ReferenciaRegra calculo = classificacao.RegraCalculo;
        ReferenciaRegra?[] citadas = [calculo, classificacao.RegraArredondamento, classificacao.RegraOrdemAlocacao];
        foreach (ReferenciaRegra citada in citadas.OfType<ReferenciaRegra>().Where(static citada => !RegrasDaNota.Contains((citada.Codigo, citada.Versao))))
            yield return Sem(citada, MotivoDaFaltaDeCalculo.RegraDesconhecida);
        if (!classificacao.BaseadoEmEnem || etapaId is null)
            yield return Sem(calculo, MotivoDaFaltaDeCalculo.NotaNaoVemSoDoEnem);
        if (classificacao.EscalaNotaFinal != EscalaDoEnem)
            yield return Sem(calculo, MotivoDaFaltaDeCalculo.EscalaDaNotaFinal);
    }

    private static RegraSemCalculo[] DoAcrescimo(ConfiguracaoDoFada? fada) =>
        fada is null || CalculoDaNotaFinal.PossuiPara(fada)
            ? []
            : [Sem(fada.Regra, CalculoDaNotaFinal.Possui(fada.Regra.Codigo, fada.Regra.Versao)
                ? MotivoDaFaltaDeCalculo.TetoDoAcrescimo
                : MotivoDaFaltaDeCalculo.RegraDesconhecida)];

    // A ausência nunca tem cálculo: na etapa do ENEM quem a apura é a regra da falta em dia de prova, e das outras etapas não vem resultado.
    private static RegraSemCalculo[] DaEliminacao(RegraEliminacao regra, Guid? etapaDoEnem, ConfiguracaoDoFada? fada) => regra.Parametros switch
    {
        _ when !ApuracaoDasEliminacoes.Possui(regra.Regra.Codigo, regra.Regra.Versao) => [Sem(regra.Regra, MotivoDaFaltaDeCalculo.RegraDesconhecida)],
        ParametrosEliminacaoPorAusenciaNaEtapa => [Sem(regra.Regra, MotivoDaFaltaDeCalculo.ResultadoDaEtapaIndisponivel)],
        ParametrosEliminacaoPorNotaMinimaNaEtapa minima when minima.EtapaId != etapaDoEnem => [Sem(regra.Regra, MotivoDaFaltaDeCalculo.ResultadoDaEtapaIndisponivel)],
        ParametrosEliminacaoPorNotaMinimaNaEtapa minima when !RegrasDaEscolhaDaEdicao.PossuiPara(fada, [regra], minima.EtapaId) =>
            [Sem(regra.Regra, MotivoDaFaltaDeCalculo.NotaDaEtapaComAcrescimo)],
        _ => [],
    };

    private static RegraSemCalculo[] DoDesempate(CriterioDesempate criterio, Guid? etapaDoEnem, ConfiguracaoDoFada? fada) => criterio.Parametros switch
    {
        _ when !ComparacoesDoDesempate.Possui(criterio.Regra.Codigo, criterio.Regra.Versao) => [Sem(criterio.Regra, MotivoDaFaltaDeCalculo.RegraDesconhecida)],
        ParametrosDesempateMaiorNotaEtapa maior when maior.EtapaId != etapaDoEnem => [Sem(criterio.Regra, MotivoDaFaltaDeCalculo.ResultadoDaEtapaIndisponivel)],
        ParametrosDesempateMaiorNotaEtapa when fada is not null => [Sem(criterio.Regra, MotivoDaFaltaDeCalculo.NotaDaEtapaComAcrescimo)],
        _ => [],
    };

    private static IEnumerable<RegraSemCalculo> DoPreenchimento(PreenchimentoDasVagas? preenchimento)
    {
        ReferenciaRegra?[] citadas = [preenchimento?.RegraDeOcupacao, preenchimento?.RegraDoQuadro, preenchimento?.RegraDoMomento];
        return citadas.OfType<ReferenciaRegra>()
            .Where(static citada => !OcupacaoDaOferta.Possui(citada.Codigo, citada.Versao))
            .Select(static citada => Sem(citada, MotivoDaFaltaDeCalculo.RegraDesconhecida));
    }

    private static RegraSemCalculo Sem(ReferenciaRegra regra, MotivoDaFaltaDeCalculo motivo) => new(regra.Codigo, regra.Versao, motivo);
}
