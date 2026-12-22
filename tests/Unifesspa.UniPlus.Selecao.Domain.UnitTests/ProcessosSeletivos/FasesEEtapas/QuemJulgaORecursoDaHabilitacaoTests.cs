namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.RecursosParaQuemJulga;

using Nivel = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas.QuemJulgaORecurso.Nivel;

/// <summary>
/// A habilitação com um só prazo de recurso, aberto na fase, contra as decisões da análise documental, da heteroidentificação e da
/// avaliação biopsicossocial, cada uma tomada numa etapa.
/// </summary>
public sealed class QuemJulgaORecursoDaHabilitacaoTests
{
    private const string Habilitacao = "HABILITACAO";

    private static ModeloDeFase FaseDaHabilitacao() => FaseComRecurso(
        Habilitacao,
        [
            Procedimento(TipoMotivoDeDecisao.AnaliseDocumental),
            Procedimento(TipoMotivoDeDecisao.Heteroidentificacao),
            Procedimento(TipoMotivoDeDecisao.AvaliacaoBiopsicossocial),
        ],
        false,
        BancasDeTeste.DeRecursosDaFase());

    private static ModeloDeEtapa Etapa(string nome, TipoDeBanca banca, TipoMotivoDeDecisao decide, params BancaDaEtapa[] deRecursos) =>
        EtapaNaFase(Habilitacao, nome) with { TiposDeDecisao = [decide.Codigo()], Bancas = [NaEtapa(Avaliadora(banca, false, decide)), .. deRecursos] };

    private static ModeloDeEtapa[] EtapasDaHabilitacao(params BancaDaEtapa[] deRecursosDaBiopsicossocial) =>
    [
        EtapaNaFase(Habilitacao, "Pré-análise"),
        Etapa("Análise documental", TipoDeBanca.AnaliseDocumental, TipoMotivoDeDecisao.AnaliseDocumental),
        Etapa("Heteroidentificação", TipoDeBanca.Heteroidentificacao, TipoMotivoDeDecisao.Heteroidentificacao, BancasDeTeste.DeRecursosDaEtapa()),
        Etapa("Avaliação biopsicossocial", TipoDeBanca.AvaliacaoBiopsicossocial, TipoMotivoDeDecisao.AvaliacaoBiopsicossocial, deRecursosDaBiopsicossocial),
    ];

    private static Dictionary<TipoMotivoDeDecisao, (int? Etapa, Nivel Nivel)> QuemJulga(ModeloDeEtapa[] etapas) =>
        QuemJulgaORecurso.Itens(Fases(FaseDaHabilitacao()), Etapas(etapas))
            .ToDictionary(static item => item.Procedimento!.TipoDeDecisao, static item => (item.Decisao.EtapaQueDecidiu?.Posicao, item.Nivel));

    [Fact(DisplayName = "A heteroidentificação é julgada pela banca de recursos da própria etapa, e as outras duas decisões pela da fase")]
    public void SoAHeteroidentificacaoTemBancaDeRecursos_AsOutrasVaoABancaDaFase()
    {
        QuemJulga(EtapasDaHabilitacao()).Should().BeEquivalentTo(new Dictionary<TipoMotivoDeDecisao, (int?, Nivel)>
        {
            [TipoMotivoDeDecisao.AnaliseDocumental] = (1, Nivel.BancaDeRecursosDaFase),
            [TipoMotivoDeDecisao.Heteroidentificacao] = (2, Nivel.BancaDeRecursosDaEtapa),
            [TipoMotivoDeDecisao.AvaliacaoBiopsicossocial] = (3, Nivel.BancaDeRecursosDaFase),
        });
        QuemJulgaORecurso.SemBanca(Fases(FaseDaHabilitacao()), Etapas(EtapasDaHabilitacao())).Should().BeEmpty();
    }

    [Fact(DisplayName = "Com banca de recursos na etapa da avaliação biopsicossocial, é ela que julga o recurso dessa avaliação")]
    public void ComBancaDeRecursosNaBiopsicossocial_JulgaADaEtapa() =>
        QuemJulga(EtapasDaHabilitacao(BancasDeTeste.DeRecursosDaEtapa()))[TipoMotivoDeDecisao.AvaliacaoBiopsicossocial]
            .Should().Be((3, Nivel.BancaDeRecursosDaEtapa));
}
