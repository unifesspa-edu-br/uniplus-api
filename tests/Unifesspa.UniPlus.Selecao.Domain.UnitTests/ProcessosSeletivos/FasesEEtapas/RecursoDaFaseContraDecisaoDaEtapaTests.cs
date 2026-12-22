namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.RecursosParaQuemJulga;

using Nivel = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas.QuemJulgaORecurso.Nivel;

/// <summary>
/// Quem julga o recurso aberto na fase contra a decisão tomada numa etapa dela: a banca de recursos da etapa, a da fase e, sem
/// nenhuma, as que avaliaram o item. Cada etapa que decidiu tem a própria resposta.
/// </summary>
public sealed class RecursoDaFaseContraDecisaoDaEtapaTests
{
    private const string Fase = "AVALIACAO";
    private const string Papel = "Julga o recurso em 1ª instância";

    private static readonly ProcedimentoDeRecursoDeclarado[] DaNota = [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa)];

    private static readonly string[] DeclaraANota = [TipoMotivoDeDecisao.NotaDaEtapa.Codigo()];

    private static readonly TipoDeBancaCopiado Entrevista = Avaliadora(TipoDeBanca.Entrevista, false, TipoMotivoDeDecisao.NotaDaEtapa);

    private static IReadOnlyList<QuemJulgaORecurso.ItemJulgado> Itens(ModeloDeFase fase, params ModeloDeEtapa[] etapas) =>
        QuemJulgaORecurso.Itens(Fases(fase), Etapas(etapas));

    private static IReadOnlyList<FieldError> Recusas(ModeloDeFase fase, params ModeloDeEtapa[] etapas) =>
        QuemJulgaORecurso.SemBanca(Fases(fase), Etapas(etapas));

    private static ModeloDeEtapa QueDeclara(string nome, params BancaDaEtapa[] bancas) =>
        EtapaNaFase(Fase, nome) with { TiposDeDecisao = DeclaraANota, Bancas = bancas };

    private static (int? Etapa, Nivel Nivel)[] QuemDecidiuEQuemJulga(IEnumerable<QuemJulgaORecurso.ItemJulgado> itens) =>
        [.. itens.Select(static item => (item.Decisao.EtapaQueDecidiu?.Posicao, item.Nivel))];

    [Fact(DisplayName = "A banca de recursos da etapa julga antes da banca de recursos da fase, mesmo com o recurso aberto na fase")]
    public void BancaDeRecursosDaEtapa_JulgaAntesDaBancaDaFase()
    {
        ModeloDeFase fase = FaseComRecurso(Fase, DaNota, false, BancasDeTeste.DeRecursosDaFase());

        QuemDecidiuEQuemJulga(Itens(fase, QueDeclara("Entrevista", NaEtapa(Entrevista), BancasDeTeste.DeRecursosDaEtapa())))
            .Should().Equal((0, Nivel.BancaDeRecursosDaEtapa));
    }

    [Fact(DisplayName = "Cada etapa que decidiu tem o próprio item, na ordem das posições: com banca de recursos julga a dela, sem banca julga a da fase")]
    public void DuasEtapasQueDecidiram_CadaUmaComQuemAJulga()
    {
        ModeloDeFase fase = FaseComRecurso(Fase, DaNota, false, BancasDeTeste.DeRecursosDaFase());
        ModeloDeEtapa semBancaDeRecursos = QueDeclara("Entrevista", NaEtapa(Entrevista));
        ModeloDeEtapa comBancaDeRecursos = QueDeclara("Prova", NaEtapa(Entrevista), BancasDeTeste.DeRecursosDaEtapa());

        QuemDecidiuEQuemJulga(Itens(fase, semBancaDeRecursos, comBancaDeRecursos))
            .Should().Equal((0, Nivel.BancaDeRecursosDaFase), (1, Nivel.BancaDeRecursosDaEtapa));
    }

    [Fact(DisplayName = "Sem banca de recursos, julgam só as bancas que avaliaram na etapa que decidiu")]
    public void SemBancaDeRecursos_JulgamSoAsAvaliadorasDaEtapaQueDecidiu()
    {
        IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens =
            Itens(FaseComRecurso(Fase, DaNota), QueDeclara("Entrevista", NaEtapa(Entrevista)), QueDeclara("Prova", NaEtapa(Entrevista), NaEtapa(Entrevista)));

        itens.Select(static item => item.Avaliadoras.Count).Should().Equal(1, 2);
        itens.Should().OnlyContain(static item => item.Nivel == Nivel.BancasQueAvaliaramOItem);
    }

    [Fact(DisplayName = "A etapa que declara o tipo de decisão e não tem quem o avalie é julgada pela banca da fase que o avaliou")]
    public void EtapaQueDeclaraSemAvaliadora_JulgaAAvaliadoraDaFase()
    {
        ModeloDeFase fase = FaseComRecurso(Fase, DaNota, false, NaFase(Entrevista));

        IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens = Itens(fase, QueDeclara("Entrevista"));

        QuemDecidiuEQuemJulga(itens).Should().Equal((null, Nivel.BancasQueAvaliaramOItem), (0, Nivel.BancasQueAvaliaramOItem));
        Recusas(fase, QueDeclara("Entrevista")).Should().BeEmpty();
    }

    [Fact(DisplayName = "A etapa com banca que avalia o tipo decidiu, mesmo sem declarar o tipo; a que não declara nem avalia não decidiu")]
    public void EtapaComAvaliadora_DecidiuSemDeclararOTipo()
    {
        ModeloDeEtapa comAvaliadora = EtapaNaFase(Fase, "Entrevista") with { Bancas = [NaEtapa(Entrevista)] };

        QuemDecidiuEQuemJulga(Itens(FaseComRecurso(Fase, DaNota), EtapaNaFase(Fase), comAvaliadora))
            .Should().Equal((1, Nivel.BancasQueAvaliaramOItem));
    }

    [Fact(DisplayName = "A etapa de outra fase não entra no recurso da fase")]
    public void EtapaDeOutraFase_NaoEntra()
    {
        ModeloDeEtapa deOutraFase = QueDeclara("Entrevista", NaEtapa(Entrevista)) with { FaseCodigo = "OUTRA" };

        QuemDecidiuEQuemJulga(Itens(FaseComRecurso(Fase, DaNota), deOutraFase)).Should().Equal((null, Nivel.Ninguem));
    }

    [Fact(DisplayName = "Quando nenhuma etapa decidiu, a banca de recursos de uma etapa não julga o recurso da fase")]
    public void NenhumaEtapaDecidiu_ABancaDeRecursosDaEtapaNaoJulga()
    {
        ModeloDeEtapa soComBancaDeRecursos = EtapaNaFase(Fase) with { Bancas = [BancasDeTeste.DeRecursosDaEtapa()] };

        QuemDecidiuEQuemJulga(Itens(FaseComRecurso(Fase, DaNota), soComBancaDeRecursos)).Should().Equal((null, Nivel.Ninguem));
    }

    [Fact(DisplayName = "Com alvo em item de avaliação, a banca de recursos da etapa do alvo julga antes da banca da fase")]
    public void AlvoEmItem_JulgaABancaDeRecursosDaEtapaDoAlvo()
    {
        Guid item = Guid.CreateVersion7();
        ProcedimentoDeRecursoDeclarado[] doItem = [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa, AlvoDoProcedimentoDeRecurso.DoItem(item))];
        ModeloDeFase fase = FaseComRecurso(Fase, doItem, false, BancasDeTeste.DeRecursosDaFase());
        ModeloDeEtapa doAlvo = QueDeclara("Com alvo", BancasDeTeste.DeRecursosDaEtapa()) with { Itens = [new ItemDeAvaliacaoDeclarado(item, "Item", 10m)] };

        QuemDecidiuEQuemJulga(Itens(fase, QueDeclara("Outra"), doAlvo)).Should().Equal((1, Nivel.BancaDeRecursosDaEtapa));
    }

    [Fact(DisplayName = "O alvo que nenhuma etapa contém não some da conferência: a decisão é da fase, e sem banca é recusada")]
    public void AlvoQueNenhumaEtapaContem_DecisaoDaFase()
    {
        ProcedimentoDeRecursoDeclarado[] doItem = [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa, AlvoDoProcedimentoDeRecurso.DoItem(Guid.CreateVersion7()))];
        ModeloDeFase fase = FaseComRecurso(Fase, doItem);

        QuemDecidiuEQuemJulga(Itens(fase, QueDeclara("Entrevista", NaEtapa(Entrevista)))).Should().Equal((null, Nivel.Ninguem));
        Recusas(fase, QueDeclara("Entrevista", NaEtapa(Entrevista))).Should().ContainSingle();
    }

    [Fact(DisplayName = "Com duas etapas do mesmo tipo e uma sem quem julgue, a recusa cita a posição dessa etapa")]
    public void DuasEtapasEUmaSemBanca_RecusaCitaAPosicaoDaEtapa()
    {
        FieldError recusa = Recusas(FaseComRecurso(Fase, DaNota), QueDeclara("Entrevista", NaEtapa(Entrevista)), QueDeclara("Prova"))
            .Should().ContainSingle().Subject;

        recusa.Field.Should().Be("fases[0].bancasRequeridas");
        recusa.Error.Code.Should().Be("Cronograma.RecursoSemBanca");
        recusa.Error.Message.Should().Be(
            $"A fase 'Fase de avaliação' admite recurso de Nota da etapa contra a decisão da etapa na posição 2, e nenhuma banca prevista o julga em 1ª instância: nem a etapa nem a fase têm banca com o papel '{Papel}', nem banca que tenha avaliado esse item. Acrescente uma dessas bancas.");
    }

    [Fact(DisplayName = "A etapa que só tem banca de recursos tem quem julgue o recurso aberto na fase")]
    public void EtapaSoComBancaDeRecursos_SemRecusa() =>
        Recusas(FaseComRecurso(Fase, DaNota), QueDeclara("Prova", BancasDeTeste.DeRecursosDaEtapa())).Should().BeEmpty();

    [Fact(DisplayName = "Os tipos de decisão recusados de uma etapa da fase deixam o recurso sem alvo pendente, sem causa")]
    public void TiposDeDecisaoRecusadosNaEtapa_SemAlvo_FicaPendente()
    {
        ModeloDeEtapa recusada = EtapaNaFase(Fase) with { TiposDeDecisao = ["CODIGO_QUE_NAO_EXISTE"] };

        Itens(FaseComRecurso(Fase, DaNota), recusada).Should().OnlyContain(static item => item.Indeterminado);
        Recusas(FaseComRecurso(Fase, DaNota), recusada).Should().BeEmpty();
    }

    [Fact(DisplayName = "Com alvo em item, os tipos de decisão recusados da etapa não deixam o recurso pendente")]
    public void TiposDeDecisaoRecusadosNaEtapa_ComAlvo_NaoFicaPendente()
    {
        Guid item = Guid.CreateVersion7();
        ProcedimentoDeRecursoDeclarado[] doItem = [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa, AlvoDoProcedimentoDeRecurso.DoItem(item))];
        ModeloDeEtapa recusada = EtapaNaFase(Fase) with { TiposDeDecisao = ["CODIGO_QUE_NAO_EXISTE"], Itens = [new ItemDeAvaliacaoDeclarado(item, "Item", 10m)] };

        Itens(FaseComRecurso(Fase, doItem), recusada).Should().ContainSingle().Which.Indeterminado.Should().BeFalse();
    }

    [Fact(DisplayName = "O recurso da fase não acrescenta etapa julgada à banca da fase, que segue conferida só pelo quórum")]
    public void RecursoDaFase_NaoAcrescentaEtapaJulgadaABancaDaFase()
    {
        CronogramaDoProcesso cronograma = Fases(FaseComRecurso(Fase, DaNota, false, BancasDeTeste.DeRecursosDaFase()));

        IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens = QuemJulgaORecurso.Itens(cronograma, Etapas(QueDeclara("Entrevista", NaEtapa(Entrevista))));

        itens.Should().ContainSingle().Which.Nivel.Should().Be(Nivel.BancaDeRecursosDaFase);
        QuemJulgaORecurso.EtapasJulgadasPelaFase(itens, cronograma.Fases[0]).Should().BeEmpty();
    }

    [Fact(DisplayName = "Com várias etapas avaliadas por banca que encerra o recurso na 1ª instância, a recusa da instância superior sai uma vez")]
    public void InstanciaSuperiorComVariasEtapas_UmaSoRecusa()
    {
        TipoDeBancaCopiado queEncerra = Avaliadora(TipoDeBanca.Entrevista, true, TipoMotivoDeDecisao.NotaDaEtapa);

        QuemJulgaORecurso.InstanciaSuperiorNaoAdmitida(
            Fases(FaseComRecurso(Fase, DaNota, true)),
            Etapas(QueDeclara("Entrevista", NaEtapa(queEncerra)), QueDeclara("Prova", NaEtapa(queEncerra)))).Should().ContainSingle();
    }
}
