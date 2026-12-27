namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A versão vigente do processo publicado de teste com o que o cálculo da classificação atende. O processo publicável homologa as
/// inscrições e usa a escala de 0 a 100, e o cálculo ainda não atende nenhum dos dois; as inscrições seguem na versão publicada.
/// </summary>
internal static class ConfiguracaoComCalculoDeTeste
{
    internal static ConfiguracaoVigente De(ConfiguracaoVigente vigente) => vigente with { Configuracao = De(vigente.Configuracao) };

    /// <param name="fases">Fases acrescentadas ao cronograma publicado, como a do resultado da classificação.</param>
    internal static ConfiguracaoPublicada De(ConfiguracaoPublicada publicada, params FaseCronograma[] fases) => new(
        SemHomologacao(publicada.Cronograma, fases), NaEscalaDoEnem(publicada.Avaliacao), publicada.Vagas,
        publicada.Exigencias, publicada.Coleta, publicada.DivulgacaoETaxa, publicada.IdentificadorLegivel)
    {
        DatasDeReferenciaDosDados = publicada.DatasDeReferenciaDosDados,
        Nome = publicada.Nome,
    };

    /// <summary>A mesma configuração, já atendida pelo cálculo, que elimina quem fica abaixo de 400 na redação.</summary>
    internal static ConfiguracaoPublicada ComCorteNaRedacao(ConfiguracaoPublicada publicada) =>
        ComEliminacao(publicada, new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400));

    /// <summary>A mesma configuração, já atendida pelo cálculo, que elimina quem falta a um dia de prova ou não tem resultado no INEP.</summary>
    internal static ConfiguracaoPublicada ComFaltaEmDiaDeProva(ConfiguracaoPublicada publicada) =>
        ComEliminacao(publicada, new ParametrosEliminacaoPorFaltaEmDiaDeProvaDoEnem());

    private static ConfiguracaoPublicada ComEliminacao(ConfiguracaoPublicada publicada, ParametrosRegraEliminacao parametros) => new(publicada.Cronograma,
        NaEscalaDoEnem(publicada.Avaliacao, Eliminacao(parametros)), publicada.Vagas, publicada.Exigencias, publicada.Coleta,
        publicada.DivulgacaoETaxa, publicada.IdentificadorLegivel)
    {
        DatasDeReferenciaDosDados = publicada.DatasDeReferenciaDosDados,
    };

    /// <summary>A mesma configuração com uma única opção de curso, a que o cálculo sabe preencher.</summary>
    internal static ConfiguracaoPublicada ComUmaOpcao(ConfiguracaoPublicada publicada) => new(publicada.Cronograma, publicada.Avaliacao,
        ComUmaOpcao(publicada.Vagas), publicada.Exigencias, publicada.Coleta, publicada.DivulgacaoETaxa, publicada.IdentificadorLegivel)
    {
        DatasDeReferenciaDosDados = publicada.DatasDeReferenciaDosDados,
        Nome = publicada.Nome,
    };

    private static VagasDeclaradas ComUmaOpcao(VagasDeclaradas vagas) => new(vagas.DistribuicaoVagas, new(1, false),
        vagas.AplicaFada, vagas.Fada, vagas.Cascata, vagas.AtendimentoEspecializado, vagas.Preenchimento);

    private static CronogramaDeclarado SemHomologacao(CronogramaDeclarado cronograma, FaseCronograma[] outras) => new(
        cronograma.Localidade, cronograma.AlgoritmoContagemPrazo, [.. cronograma.CronogramaFases.Where(static fase => fase.RegraDeHomologacao is null), .. outras]);

    private static RegraEliminacao Eliminacao(ParametrosRegraEliminacao parametros) =>
        RegraEliminacao.Criar(Regra(parametros.RegraCorrespondente().Codigo()), parametros).Value!;

    private static AvaliacaoDeclarada NaEscalaDoEnem(AvaliacaoDeclarada avaliacao, params RegraEliminacao[] eliminacoes) => new(avaliacao.Etapas, avaliacao.CriteriosDesempate, ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
    {
        RegraCalculo = Regra(RegraDeCalculoDaNota.MediaPonderada.Codigo()),
        RegraArredondamento = Regra(RegraDeArredondamentoDaNota.Truncar.Codigo()),
        CasasArredondamento = 2,
        RegraOrdemAlocacao = Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo()),
        BaseadoEmEnem = true,
        ResolucaoPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Resolucao,
        QuadroPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Completo(),
        EscalaNotaFinal = 1000m,
        RegrasEliminacao = [.. avaliacao.Classificacao?.RegrasEliminacao ?? [], .. eliminacoes],
    }).Value!);

    private static ReferenciaRegra Regra(string codigo) => ReferenciaRegra.De(codigo, "v1", new string('a', 64));
}
