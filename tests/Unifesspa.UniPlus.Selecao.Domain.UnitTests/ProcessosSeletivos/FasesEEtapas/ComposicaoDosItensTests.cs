namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma.ModeloDeFase;

/// <summary>
/// As declarações que a gravação recusaria, carregadas do banco, nunca tiram um item do painel: todos saem, e fica
/// vermelho exatamente o item da regra que a declaração viola, ou o que não se consegue conferir por causa dela.
/// </summary>
public sealed class ComposicaoDosItensTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 3, 2, 12, 0, 0, TimeSpan.Zero);

    private static IReadOnlyList<ItemConformidade> Itens(ProcessoSeletivo processo) => Itens(processo, processo.Declaracao());

    private static IReadOnlyList<ItemConformidade> Itens(ProcessoSeletivo processo, ConfiguracaoDeclarada lida) =>
        ItensDoCronograma.Avaliar(lida, CadastrosDeTeste.Para(processo));

    private static string[] Pendentes(IReadOnlyList<ItemConformidade> itens) => [.. itens.Where(static item => !item.Ok).Select(static item => item.Codigo)];

    private static FaseCronograma FaseCarregada(string codigo, int ordem, DateTimeOffset inicio, DateTimeOffset fim, bool comRecurso = false)
    {
        ProdutoDaFase preliminar = Preliminar($"RESULTADO_{codigo}");

        return FaseCronograma.Reidratar(Unifesspa.UniPlus.Selecao.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
            Guid.CreateVersion7(),
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), codigo, OrigemDataFase.NoEdital, false, false, false, false),
            new DecisoesDeCronogramaDaFase(ordem, inicio, fim, UnidadesDeTeste.Ceps),
            new PublicacoesDaFase([preliminar, Definitivo($"RESULTADO_{codigo}")], false, comRecurso ? RecursoAncoradoEm(preliminar.Id) : null),
            []);
    }

    private static EtapaProcesso EtapaCarregada(string nome, int ordem, string faseCodigo, CaraterEtapa carater = CaraterEtapa.Classificatoria, decimal? peso = 1m) =>
        ApoioDeEtapaReidratada.DeProvaObjetiva(Guid.CreateVersion7(), nome, ordem, faseCodigo, peso ?? 0m, carater: carater);

    [Fact(DisplayName = "O processo conforme tem os trinta e nove itens do cronograma, todos conformes")]
    public void Itens_ProcessoConforme_TodosVerdes()
    {
        IReadOnlyList<ItemConformidade> itens = Itens(ApoioDaPublicacaoDoProcessoSeletivo.NovoProcessoConforme());

        itens.Should().HaveCount(39);
        Pendentes(itens).Should().BeEmpty();
    }

    [Fact(DisplayName = "A fase carregada com a âncora do recurso inválida deixa vermelhos o item da âncora e o do recurso sem banca de análise, e nenhum outro")]
    public void Itens_FaseComAncoraInvalida_AncoraERecursoSemBancaPendentes()
    {
        ProcessoSeletivo processo = ApoioDaPublicacaoDoProcessoSeletivo.NovoProcessoConforme();
        FaseCronograma fase = FaseReidratadaBuilder.De(FaseCarregada("RECURSO", 2, Inicio, Inicio.AddDays(9), comRecurso: true)).SemProdutos().Montar();

        IReadOnlyList<ItemConformidade> itens = Itens(processo, ConfiguracaoLidaBuilder.Do(processo).ComFase(fase).Montar());

        itens.Should().HaveCount(39);
        Pendentes(itens).Should().Equal("cronograma_ancora_do_recurso", "cronograma_recurso_com_banca_que_julga");
    }

    [Fact(DisplayName = "A fase carregada com o período invertido deixa pendentes o item das declarações das fases e o do período da etapa que a declara")]
    public void Itens_FaseComJanelaInvertida_ItemDaJanelaDaEtapaVermelho()
    {
        ProcessoSeletivo processo = ApoioDaPublicacaoDoProcessoSeletivo.NovoProcessoConforme();
        EtapaProcesso etapa = EtapaCarregada("Redação", 2, "PROVA");
        etapa.DefinirJanelaEParecer(Inicio.AddDays(2), Inicio.AddDays(3), emiteParecerIndividual: false).IsSuccess.Should().BeTrue();
        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(processo)
            .ComFase(FaseCarregada("PROVA", 2, Inicio.AddDays(9), Inicio)).ComEtapa(etapa).Montar();

        IReadOnlyList<ItemConformidade> itens = Itens(processo, lida);

        itens.Should().HaveCount(39);
        Pendentes(itens).Should().Equal("cronograma_fases_declaradas", "cronograma_etapa_fora_da_janela_da_fase");
    }

    [Fact(DisplayName = "A etapa carregada com a avaliação recusada deixa pendente só o item das declarações das etapas")]
    public void Itens_EtapaComAvaliacaoRecusada_SoOItemDasDeclaracoesPendente()
    {
        ProcessoSeletivo processo = ApoioDaPublicacaoDoProcessoSeletivo.NovoProcessoConforme();
        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(processo)
            .ComEtapa(EtapaCarregada("Entrevista", 2, "RESULTADO_FINAL", CaraterEtapa.Eliminatoria, peso: 3m)).Montar();

        IReadOnlyList<ItemConformidade> itens = Itens(processo, lida);

        itens.Should().HaveCount(39);
        Pendentes(itens).Should().Equal("etapas_declaradas");
    }
}
