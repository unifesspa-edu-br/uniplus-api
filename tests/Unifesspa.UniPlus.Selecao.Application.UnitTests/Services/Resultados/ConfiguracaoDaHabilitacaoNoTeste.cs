namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Resultados;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class ConfiguracaoDaHabilitacaoNoTeste
{
    internal static FaseCronograma Fase() => CenarioDoResultadoDaChamada.FaseComBancas(
        BancaRequerida.Criar(ChaveLocal.Criar("documental").Value!, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), []));

    internal static EtapaProcesso Etapa(string chave)
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.CriarComCaracteristicas(Guid.NewGuid(), "CONF", "Conferência", new(false, false, false, false, true)).Value!;
        EtapaProcesso etapa = EtapaProcesso.Criar(ChaveLocal.Criar(chave).Value!,
            new("Conferência", CaraterEtapa.Conferencia, tipo, 1, "HABILITACAO"), new(null, null, null, null, null, null, null)).Value!;
        ProdutoDaEtapa item = ProdutoDaEtapa.Criar(CenarioDoResultadoDaChamada.Ato, PapelDaPublicacaoPrevista.Preliminar);
        etapa.DefinirProdutos([item]);
        etapa.DefinirRecursos([RecursoDaEtapa.Criar(RegrasDoCatalogoDeTeste.PrazoContadoDaPublicacaoDoAto.Referencia(),
            ParametrosDoRecursoDeTeste.Declarados() with { FormaDeAberturaDoRecurso = FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado.Codigo() }, item.Id).Value!]);
        etapa.DefinirBancas([BancaDaEtapa.Criar(ChaveLocal.Criar("documental").Value!, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental))]);
        return etapa;
    }

    internal static ConfiguracaoPublicada Com(ConfiguracaoPublicada configuracao, FaseCronograma fase, IReadOnlyList<EtapaProcesso> etapas)
    {
        CronogramaDeclarado cronograma = configuracao.Cronograma;
        AvaliacaoDeclarada avaliacao = configuracao.Avaliacao;
        return new(new(cronograma.Localidade, cronograma.AlgoritmoContagemPrazo, [.. cronograma.CronogramaFases, fase], cronograma.ConferenciasDasBancas),
            new([.. avaliacao.Etapas, .. etapas], avaliacao.CriteriosDesempate, avaliacao.Classificacao), configuracao.Vagas,
            configuracao.Exigencias, configuracao.Coleta, configuracao.DivulgacaoETaxa, configuracao.IdentificadorLegivel);
    }
}
