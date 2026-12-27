namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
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

        return FaseCronograma.Reidratar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
            Guid.CreateVersion7(),
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), codigo, OrigemDataFase.NoEdital, false, false, false, false),
            new DecisoesDeCronogramaDaFase(ordem, inicio, fim, UnidadesDeTeste.Ceps),
            new PublicacoesDaFase([preliminar, Definitivo($"RESULTADO_{codigo}")], comRecurso ? RecursoComFormulario(preliminar.Id) : null),
            []);
    }

    private static RegraRecursoFase RecursoComFormulario(Guid produtoId) => RegraRecursoFase.Criar(
        ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('a', 64)),
        ParametrosDoRecursoDeTeste.Declarados(48m, UnidadePrazo.Horas) with { FormularioCodigo = "RECURSO_TESTE" }, produtoId).Value!;

    private static ConfiguracaoDeclarada ComFormulario(ConfiguracaoDeclarada lida, FaseCronograma fase)
    {
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(lida.Cronograma.CronogramaFases);
        FormularioDeclarado declarado = new(CodigoDoFormulario.Criar("RECURSO_TESTE").Value!, fase.Id, false);
        FormularioProcesso formulario = FormularioProcesso.Criar(declarado, cronograma, null, FormularioDeTeste.Paginas()).Value!;
        ColetaDeclarada coleta = lida.Coleta;
        ColetaDeclarada nova = new(coleta.Campos, coleta.GruposColetados, [.. coleta.Formularios, formulario], coleta.TermosExigidos,
            coleta.OpcoesDeclaradas, coleta.RegrasDerivacao, coleta.ReferenciaTemporalDados);
        return new(lida.Identidade, lida.Cronograma, lida.Avaliacao, lida.Vagas, lida.Exigencias, nova, lida.DivulgacaoETaxa);
    }

    private static EtapaProcesso EtapaCarregada(string nome, int ordem, string faseCodigo, CaraterEtapa carater = CaraterEtapa.Classificatoria, decimal? peso = 1m) =>
        ApoioDeEtapaReidratada.DeProvaObjetiva(Guid.CreateVersion7(), nome, ordem, faseCodigo, peso ?? 0m, carater: carater);

    [Fact(DisplayName = "O processo conforme tem os 52 itens do cronograma, todos conformes")]
    public void Itens_ProcessoConforme_TodosVerdes()
    {
        IReadOnlyList<ItemConformidade> itens = Itens(ApoioDaPublicacaoDoProcessoSeletivo.NovoProcessoConforme());

        itens.Should().HaveCount(52);
        itens.Should().ContainSingle(item => item.Codigo == "cronograma_votacao_do_recurso_aceita");
        itens[11].Codigo.Should().Be("cronograma_importacao_do_inep_antes_da_homologacao");
        itens[22].Codigo.Should().Be("cronograma_procedimento_de_recurso");
        itens[23].Codigo.Should().Be("cronograma_formulario_do_recurso");
        Pendentes(itens).Should().BeEmpty();
    }

    [Fact(DisplayName = "A fase carregada com a âncora do recurso inválida deixa vermelhos o item da âncora e o do recurso sem banca de análise, e nenhum outro")]
    public void Itens_FaseComAncoraInvalida_AncoraERecursoSemBancaPendentes()
    {
        ProcessoSeletivo processo = ApoioDaPublicacaoDoProcessoSeletivo.NovoProcessoConforme();
        FaseCronograma fase = FaseReidratadaBuilder.De(FaseCarregada("RECURSO", 2, Inicio, Inicio.AddDays(9), comRecurso: true)).SemProdutos().Montar();

        IReadOnlyList<ItemConformidade> itens = Itens(processo, ComFormulario(ConfiguracaoLidaBuilder.Do(processo).ComFase(fase).Montar(), fase));

        itens.Should().HaveCount(52);
        Pendentes(itens).Should().Equal("cronograma_ancora_do_recurso", "cronograma_recurso_com_banca_que_julga");
    }

    [Fact(DisplayName = "A fase carregada com período invertido e tipo sem versão deixa os três itens pendentes")]
    public void Itens_FaseComJanelaInvertida_ItemDaJanelaDaEtapaVermelho()
    {
        ProcessoSeletivo processo = ApoioDaPublicacaoDoProcessoSeletivo.NovoProcessoConforme();
        EtapaProcesso etapa = EtapaCarregada("Redação", 2, "PROVA");
        etapa.DefinirPeriodo(Inicio.AddDays(2), Inicio.AddDays(3)).IsSuccess.Should().BeTrue();
        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(processo)
            .ComFase(FaseCarregada("PROVA", 2, Inicio.AddDays(9), Inicio)).ComEtapa(etapa).Montar();

        IReadOnlyList<ItemConformidade> itens = Itens(processo, lida);

        itens.Should().HaveCount(52);
        Pendentes(itens).Should().Equal("cronograma_fases_declaradas", "cronograma_etapa_fora_da_janela_da_fase", "cronograma_tipo_de_ato_com_versao_vigente");
    }

    [Fact(DisplayName = "A etapa carregada com a avaliação recusada deixa pendente só o item das declarações das etapas")]
    public void Itens_EtapaComAvaliacaoRecusada_SoOItemDasDeclaracoesPendente()
    {
        ProcessoSeletivo processo = ApoioDaPublicacaoDoProcessoSeletivo.NovoProcessoConforme();
        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(processo)
            .ComEtapa(EtapaCarregada("Entrevista", 2, "RESULTADO_FINAL", CaraterEtapa.Eliminatoria, peso: 3m)).Montar();

        IReadOnlyList<ItemConformidade> itens = Itens(processo, lida);

        itens.Should().HaveCount(52);
        Pendentes(itens).Should().Equal("etapas_declaradas");
    }
}
