namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

public sealed class PreliminaresConsolidadosTests
{
    private const string Fase = "HABILITACAO";

    private readonly ProdutoDaFase _item = ModeloDeFase.Preliminar("RESULTADO");
    private readonly BancaRequerida _documental = BancaDaFase(PapelDaBanca.AvaliaOMerito);
    private readonly BancaRequerida _preAnalise = BancaDaFase(PapelDaBanca.ConfereEPedeReenvio);

    [Fact(DisplayName = "O definitivo da fase em chamadas devolve o preliminar consolidado da fase")]
    public void DefinitivoDaFaseDaChamada_DefinitivoDaFase_DevolvePreliminar()
    {
        ProdutoDaFase definitivo = ProdutoDaFase.Criar("RESULTADO", PapelDaPublicacaoPrevista.Definitivo);
        ConfiguracaoPublicada configuracao = Configuracao(FaseCom(Consolidado(_item.Id), true, definitivo), []);

        DefinitivoConsolidado resultado = PreliminaresConsolidados.DefinitivoDaFaseDaChamada(configuracao, "fase", definitivo.Id)!;
        resultado.ItemId.Should().Be(definitivo.Id);
        resultado.Preliminares.Should().ContainSingle().Which.ItemId.Should().Be(_item.Id);
        resultado.FaseId.Should().Be(configuracao.Cronograma.CronogramaFases.Single().Id);
    }

    [Fact(DisplayName = "O definitivo da etapa em chamadas devolve o preliminar consolidado da etapa")]
    public void DefinitivoDaFaseDaChamada_DefinitivoDaEtapa_DevolvePreliminar()
    {
        ProdutoDaEtapa preliminar = ProdutoDaEtapa.Criar("RESULTADO", PapelDaPublicacaoPrevista.Preliminar);
        ProdutoDaEtapa definitivo = ProdutoDaEtapa.Criar("RESULTADO", PapelDaPublicacaoPrevista.Definitivo);
        EtapaProcesso etapa = Etapa(Fase, [], preliminar, FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado);
        etapa.DefinirProdutos([preliminar, definitivo]).IsSuccess.Should().BeTrue();
        ConfiguracaoPublicada configuracao = Configuracao(EmChamadas(null), [etapa]);

        DefinitivoConsolidado resultado = PreliminaresConsolidados.DefinitivoDaFaseDaChamada(configuracao, "fase", definitivo.Id)!;
        resultado.Preliminares.Should().ContainSingle().Which.ItemId.Should().Be(preliminar.Id);
        resultado.ItemId.Should().Be(definitivo.Id);
    }

    [Fact(DisplayName = "A busca pelo definitivo devolve nulo para item preliminar ou inexistente")]
    public void DefinitivoDaFaseDaChamada_ItemPreliminarOuInexistente_DevolveNulo()
    {
        ConfiguracaoPublicada configuracao = Configuracao(EmChamadas(Consolidado(_item.Id)), []);

        PreliminaresConsolidados.DefinitivoDaFaseDaChamada(configuracao, "fase", _item.Id).Should().BeNull();
        PreliminaresConsolidados.DefinitivoDaFaseDaChamada(configuracao, "fase", Guid.NewGuid()).Should().BeNull();
    }

    [Fact(DisplayName = "A busca pelo definitivo devolve nulo quando o preliminar não é consolidado")]
    public void DefinitivoDaFaseDaChamada_PreliminarNaoConsolidado_DevolveNulo()
    {
        ProdutoDaFase definitivo = ProdutoDaFase.Criar("RESULTADO", PapelDaPublicacaoPrevista.Definitivo);
        ConfiguracaoPublicada configuracao = Configuracao(FaseCom(Recurso(_item.Id, FormaDeAberturaDoRecurso.ResultadoPorBanca), true, definitivo), []);

        PreliminaresConsolidados.DefinitivoDaFaseDaChamada(configuracao, "fase", definitivo.Id).Should().BeNull();
    }

    [Fact(DisplayName = "O resultado da fase reúne as bancas de mérito da fase e das etapas dela, sem a pré-análise")]
    public void DaFaseDaChamada_PreliminarDaFase_ReuneAsBancasDeMerito()
    {
        BancaDaEtapa daEtapa = BancaDaEtapaDeMerito();
        BancaDaEtapa deOutraFase = BancaDaEtapaDeMerito();
        ConfiguracaoPublicada configuracao = Configuracao(
            EmChamadas(Consolidado(_item.Id)), [Etapa(Fase, [daEtapa]), Etapa("OUTRA", [deOutraFase])]);

        PreliminarConsolidado consolidado = PreliminaresConsolidados.DaFaseDaChamada(configuracao, "fase").Should().ContainSingle().Subject;

        consolidado.ItemId.Should().Be(_item.Id);
        consolidado.BancasDeMeritoIds.Should().BeEquivalentTo([_documental.Id, daEtapa.Id]);
    }

    [Fact(DisplayName = "O resultado de uma etapa não soma a banca da fase nem a de outra etapa")]
    public void DaFaseDaChamada_PreliminarDaEtapa_SoTemAsBancasDaEtapa()
    {
        ProdutoDaEtapa item = ProdutoDaEtapa.Criar("RESULTADO", PapelDaPublicacaoPrevista.Preliminar);
        BancaDaEtapa daEtapa = BancaDaEtapaDeMerito();
        EtapaProcesso comItem = Etapa(Fase, [daEtapa], item, FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado);
        ConfiguracaoPublicada configuracao = Configuracao(EmChamadas(recurso: null), [comItem, Etapa(Fase, [BancaDaEtapaDeMerito()])]);

        PreliminarConsolidado consolidado = PreliminaresConsolidados.DaFaseDaChamada(configuracao, "fase").Should().ContainSingle().Subject;

        consolidado.ItemId.Should().Be(item.Id);
        consolidado.BancasDeMeritoIds.Should().Equal(daEtapa.Id);
    }

    [Theory(DisplayName = "Recurso por banca ou sem forma declarada não torna o resultado consolidado")]
    [InlineData(FormaDeAberturaDoRecurso.ResultadoPorBanca)]
    [InlineData(null)]
    public void DaFaseDaChamada_OutraFormaDeRecurso_NaoEntra(FormaDeAberturaDoRecurso? forma)
    {
        ConfiguracaoPublicada configuracao = Configuracao(EmChamadas(Recurso(_item.Id, forma)), []);

        PreliminaresConsolidados.DaFaseDaChamada(configuracao, "fase").Should().BeEmpty();
    }

    [Fact(DisplayName = "A fase que não é organizada em chamadas não tem resultado consolidado por chamada")]
    public void DaFaseDaChamada_FaseSemChamadas_NaoEntra()
    {
        ConfiguracaoPublicada configuracao = Configuracao(FaseCom(Consolidado(_item.Id), emChamadas: false), []);

        PreliminaresConsolidados.DaFaseDaChamada(configuracao, "fase").Should().BeEmpty();
    }

    [Fact(DisplayName = "Pela chave da fase da chamada vêm só os resultados dela")]
    public void DaFaseDaChamada_PelaChave_SoOsDaFase()
    {
        ConfiguracaoPublicada configuracao = Configuracao(EmChamadas(Consolidado(_item.Id)), []);

        PreliminaresConsolidados.DaFaseDaChamada(configuracao, "fase").Should().ContainSingle().Which.ItemId.Should().Be(_item.Id);
        PreliminaresConsolidados.DaFaseDaChamada(configuracao, "outra").Should().BeEmpty();
    }

    private static RegraRecursoFase Recurso(Guid itemId, FormaDeAberturaDoRecurso? forma) => RegraRecursoFase.Criar(
        ApoioFaseCronograma.RegraAncorada(),
        ParametrosDoRecursoDeTeste.Declarados(48m, UnidadePrazo.Horas) with { FormaDeAberturaDoRecurso = forma?.Codigo() },
        itemId).Value!;

    private static RegraRecursoFase Consolidado(Guid itemId) => Recurso(itemId, FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado);

    private FaseCronograma EmChamadas(RegraRecursoFase? recurso) => FaseCom(recurso, emChamadas: true);

    private FaseCronograma FaseCom(RegraRecursoFase? recurso, bool emChamadas, ProdutoDaFase? definitivo = null)
    {
        ProdutoDaFase[] produtos = recurso is null ? [] : definitivo is null ? [_item] : [_item, definitivo];
        ModeloDeFase modelo = new ModeloDeFase(Fase, 1) { Bancas = [_documental, _preAnalise], RegraRecurso = recurso }.Publicando(produtos);

        return FaseCronograma.Criar(
            ChaveLocal.Criar("fase").Value!, modelo.Origem() with { OrganizadaEmChamadas = emChamadas }, modelo.Decisoes(), modelo.Publicacoes(), modelo.Bancas).Value!;
    }

    private static EtapaProcesso Etapa(string faseCodigo, BancaDaEtapa[] bancas, ProdutoDaEtapa? item = null, FormaDeAberturaDoRecurso? forma = null)
    {
        EtapaProcesso etapa = (new ModeloDeEtapa("Avaliação") { Bancas = bancas, FaseCodigo = faseCodigo }).SemNota().Criar();
        if (item is not null)
        {
            etapa.DefinirProdutos([item]).IsSuccess.Should().BeTrue();
            etapa.DefinirRecursos([RecursoDaEtapa.Criar(
                ApoioFaseCronograma.RegraAncorada(),
                ParametrosDoRecursoDeTeste.Declarados(48m, UnidadePrazo.Horas) with { FormaDeAberturaDoRecurso = forma?.Codigo() },
                item.Id).Value!]).IsSuccess.Should().BeTrue();
        }

        return etapa;
    }

    private static BancaRequerida BancaDaFase(PapelDaBanca papel) => BancaRequerida.Criar(
        ChaveLocal.Criar($"banca-{(int)papel}").Value,
        TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.AnaliseDocumental, papel),
        [],
        BancasDeTeste.Regra());

    private static BancaDaEtapa BancaDaEtapaDeMerito() => BancaDaEtapa.Criar(
        ChaveLocal.Criar("banca").Value, TiposDeBancaCopiadosDeTeste.Avaliadora(), BancasDeTeste.Regra());

    private static ConfiguracaoPublicada Configuracao(FaseCronograma fase, EtapaProcesso[] etapas) => new(
        new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, null, [fase]),
        new AvaliacaoDeclarada(etapas, [], null),
        new VagasDeclaradas([], new(1, false), false, null, null, null, null),
        new ExigenciasDeclaradas([], []),
        new ColetaDeclarada([], [], [], [], [], [], null),
        new DivulgacaoETaxaDeclaradas(null, null), null);
}
