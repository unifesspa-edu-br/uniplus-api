namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using System.Collections.Frozen;

using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere se há cálculo para tudo o que a versão publicada declara sobre a classificação.</summary>
public static class RegrasDoCalculoDaClassificacao
{
    private const string NoCalculo = "na regra de cálculo da classificação";
    private const string NaAlocacao = "na regra de ordem de alocação da classificação";

    // Cada regra é escrita aqui com a versão, para que uma versão nova pare o cálculo até alguém conferir que ela tem o mesmo sentido.
    private static readonly FrozenSet<(string Codigo, string Versao)> RegrasDaNota = new[]
    {
        (RegraDeCalculoDaNota.MediaPonderada.Codigo(), VersoesDasRegrasDoCatalogo.Primeira),
        (RegraDeArredondamentoDaNota.Truncar.Codigo(), VersoesDasRegrasDoCatalogo.Primeira),
        (RegraDeArredondamentoDaNota.ArredondarAPartirDeCinco.Codigo(), VersoesDasRegrasDoCatalogo.Primeira),
        (RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), VersoesDasRegrasDoCatalogo.Primeira),
        (RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), VersoesDasRegrasDoCatalogo.Segunda),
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
            .. classificacao.RegrasEliminacao.SelectMany((regra, indice) => DaEliminacao(regra, etapaId, vagas.Fada, $"na {indice + 1}ª regra de eliminação")),
            .. avaliacao.CriteriosDesempate.OrderBy(static criterio => criterio.Ordem).SelectMany((criterio, indice) => DoDesempate(criterio, etapaId, vagas.Fada, $"no {indice + 1}º critério de desempate")),
            .. DoPreenchimento(vagas.Preenchimento),
            .. DaCombinacao(classificacao.RegraOrdemAlocacao, vagas.Preenchimento?.RegraDoMomento),
        ];
    }

    /// <summary>
    /// Se a ordem de alocação publicada serve ao número de opções de curso. A versão 1 remaneja a vaga que sobra antes de oferecê-la à 2ª
    /// opção: com uma opção só isso não muda nada, e com duas muda quem a recebe.
    /// </summary>
    public static bool PreencheTodasAsOpcoes(ReferenciaRegra alocacao, OpcoesDeCursoDoProcesso opcoes)
    {
        ArgumentNullException.ThrowIfNull(alocacao);
        ArgumentNullException.ThrowIfNull(opcoes);
        return opcoes.Numero == 1
            || (alocacao.Codigo, alocacao.Versao) != (RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), VersoesDasRegrasDoCatalogo.Primeira);
    }

    /// <summary>A etapa do ENEM quando é a única com nota no processo; nula nos demais casos.</summary>
    internal static EtapaProcesso? EtapaDoEnem(AvaliacaoDeclarada avaliacao) =>
        avaliacao.Etapas.Where(static etapa => etapa.ComponeNota).ToList() is [{ DeclaraNotaDoEnem: true } unica] ? unica : null;

    private static IEnumerable<RegraSemCalculo> DaNota(ConfiguracaoClassificacao classificacao, Guid? etapaId)
    {
        ReferenciaRegra calculo = classificacao.RegraCalculo;
        (ReferenciaRegra? Regra, string Local)[] citadas =
        [
            (calculo, NoCalculo),
            (classificacao.RegraArredondamento, "na regra de arredondamento da classificação"),
            (classificacao.RegraOrdemAlocacao, NaAlocacao),
        ];
        foreach ((ReferenciaRegra? citada, string local) in citadas)
            if (citada is not null && !RegrasDaNota.Contains((citada.Codigo, citada.Versao)))
                yield return Sem(citada, MotivoDaFaltaDeCalculo.RegraDesconhecida, local);
        if (!classificacao.BaseadoEmEnem || etapaId is null)
            yield return Sem(calculo, MotivoDaFaltaDeCalculo.NotaNaoVemSoDoEnem, NoCalculo);
        if (classificacao.EscalaNotaFinal != EscalaDaNotaDoEnem.Maxima)
            yield return Sem(calculo, MotivoDaFaltaDeCalculo.EscalaDaNotaFinal, NoCalculo);
    }

    private static RegraSemCalculo[] DoAcrescimo(ConfiguracaoDoFada? fada) =>
        fada is null || CalculoDaNotaFinal.PossuiPara(fada)
            ? []
            : [Sem(fada.Regra, CalculoDaNotaFinal.Possui(fada.Regra.Codigo, fada.Regra.Versao)
                ? MotivoDaFaltaDeCalculo.TetoDoAcrescimo
                : MotivoDaFaltaDeCalculo.RegraDesconhecida, "no Fator de Atenuação das Desigualdades de Acesso (FADA)")];

    // A ausência nunca tem cálculo: na etapa do ENEM quem a apura é a regra da falta em dia de prova, e das outras etapas não vem resultado.
    private static RegraSemCalculo[] DaEliminacao(RegraEliminacao regra, Guid? etapaDoEnem, ConfiguracaoDoFada? fada, string local) => regra.Parametros switch
    {
        _ when !ApuracaoDasEliminacoes.Possui(regra.Regra.Codigo, regra.Regra.Versao) => [Sem(regra.Regra, MotivoDaFaltaDeCalculo.RegraDesconhecida, local)],
        ParametrosEliminacaoPorAusenciaNaEtapa => [Sem(regra.Regra, MotivoDaFaltaDeCalculo.ResultadoDaEtapaIndisponivel, local)],
        ParametrosEliminacaoPorNotaMinimaNaEtapa minima when minima.EtapaId != etapaDoEnem => [Sem(regra.Regra, MotivoDaFaltaDeCalculo.ResultadoDaEtapaIndisponivel, local)],
        ParametrosEliminacaoPorNotaMinimaNaEtapa minima when !RegrasDaEscolhaDaEdicao.PossuiPara(fada, [regra], minima.EtapaId) =>
            [Sem(regra.Regra, MotivoDaFaltaDeCalculo.NotaDaEtapaComAcrescimo, local)],
        _ => [],
    };

    private static RegraSemCalculo[] DoDesempate(CriterioDesempate criterio, Guid? etapaDoEnem, ConfiguracaoDoFada? fada, string local) => criterio.Parametros switch
    {
        _ when !ComparacoesDoDesempate.Possui(criterio.Regra.Codigo, criterio.Regra.Versao) => [Sem(criterio.Regra, MotivoDaFaltaDeCalculo.RegraDesconhecida, local)],
        ParametrosDesempateMaiorNotaEtapa maior when maior.EtapaId != etapaDoEnem => [Sem(criterio.Regra, MotivoDaFaltaDeCalculo.ResultadoDaEtapaIndisponivel, local)],
        ParametrosDesempateMaiorNotaEtapa when fada is not null => [Sem(criterio.Regra, MotivoDaFaltaDeCalculo.NotaDaEtapaComAcrescimo, local)],
        _ => [],
    };

    private static IEnumerable<RegraSemCalculo> DoPreenchimento(PreenchimentoDasVagas? preenchimento)
    {
        (ReferenciaRegra? Regra, string Local)[] citadas =
        [
            (preenchimento?.RegraDeOcupacao, "na ordem de ocupação das modalidades"),
            (preenchimento?.RegraDoQuadro, "no quadro de remanejamento"),
            (preenchimento?.RegraDoMomento, "no momento do remanejamento"),
        ];
        foreach ((ReferenciaRegra? citada, string local) in citadas)
            if (citada is not null && !OcupacaoDaOferta.Possui(citada.Codigo, citada.Versao))
                yield return Sem(citada, MotivoDaFaltaDeCalculo.RegraDesconhecida, local);
    }

    // Só se julga entre regras que têm cálculo: a desconhecida já saiu com o motivo dela.
    private static RegraSemCalculo[] DaCombinacao(ReferenciaRegra alocacao, ReferenciaRegra? momento) =>
        momento is not null && RegrasDaNota.Contains((alocacao.Codigo, alocacao.Versao)) && OcupacaoDaOferta.Possui(momento.Codigo, momento.Versao)
            && !CombinacaoDaAlocacaoComOMomento.Aceita(alocacao, momento)
            ? [Sem(alocacao, MotivoDaFaltaDeCalculo.MomentoNaoCombina, NaAlocacao)]
            : [];

    private static RegraSemCalculo Sem(ReferenciaRegra regra, MotivoDaFaltaDeCalculo motivo, string local) => new(regra.Codigo, regra.Versao, motivo, local);
}
