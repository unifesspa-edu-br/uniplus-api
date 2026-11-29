namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;

/// <summary>
/// A regra que quantifica sobre uma lista da etapa em que a leitura do documento recusou alguma parte não julga a etapa: o que
/// falta na lista pode ser o que a regra exige. As demais etapas seguem julgadas, e o item do painel fica pendente em vez de
/// aprovado por omissão.
/// </summary>
public sealed class SuspensaoPorParteRecusadaDaEtapaTests
{
    private static EtapaProcesso EtapaComPreliminarSemDefinitivo(string nome, int ordem) =>
        new ModeloDeEtapa(nome) { Ordem = ordem, Produtos = [ModeloDeEtapa.Preliminar("RESULTADO_PROVA")] }.Adotada();

    [Fact(DisplayName = "O preliminar sem definitivo não é julgado na etapa cuja lista dos produtos tem parte recusada, e a outra etapa segue julgada")]
    public void PreliminarSemDefinitivo_ComParteRecusadaNosProdutos_SuspendeSoNaEtapaDaLista()
    {
        EtapaProcesso[] etapas = [EtapaComPreliminarSemDefinitivo("Prova", 1), EtapaComPreliminarSemDefinitivo("Redação", 2)];

        EtapasDoProcesso lidas = EtapasDoProcesso.Das(etapas);
        EtapasDoProcesso comParteRecusada = EtapasDoProcesso.Das(etapas, ComPartesRecusadas("etapas[0].produtos"));

        lidas.ConferirFechamentoDoCiclo(NomesDosTiposDeAtoDeTeste.Nenhum).Select(static recusa => recusa.Field).Should().Equal("etapas[0].produtos", "etapas[1].produtos");
        comParteRecusada.ConferirFechamentoDoCiclo(NomesDosTiposDeAtoDeTeste.Nenhum).Select(static recusa => recusa.Field).Should().Equal("etapas[1].produtos");
    }

    [Fact(DisplayName = "O item do ciclo recursal fica pendente, e não aprovado, quando a lista dos produtos de uma etapa tem parte recusada")]
    public void ItemDoCicloRecursal_ComParteRecusadaNosProdutosDaEtapa_FicaPendente()
    {
        EtapaProcesso[] etapas = [new ModeloDeEtapa("Prova") { Ordem = 1 }.Adotada()];
        CronogramaDoProcesso semFases = CronogramaDoProcesso.Do([new ModeloDeFase("INSCRICAO", 1).Janela(1, 5).Adotada()]);

        CicloRecursalDoProcesso.Item(semFases, EtapasDoProcesso.Das(etapas), NomesDosTiposDeAtoDeTeste.Nenhum).Ok.Should().BeTrue();
        CicloRecursalDoProcesso.Item(semFases, EtapasDoProcesso.Das(etapas, ComPartesRecusadas("etapas[0].produtos")), NomesDosTiposDeAtoDeTeste.Nenhum).Ok.Should().BeFalse();
    }

    [Theory(DisplayName = "A publicação de referência do recurso que não é produto preliminar não é julgada na declaração quando a lista dos produtos ou a dos recursos tem parte recusada; com parte recusada nos recursos, quem a confere é a leitura do documento")]
    [InlineData(null, true)]
    [InlineData("etapas[0].produtos", false)]
    [InlineData("etapas[0].recursos", false)]
    public void PublicacaoDeReferenciaDoRecurso_ParteRecusadaNosProdutosOuNosRecursosSuspendeNaDeclaracao(string? parteRecusada, bool julgada)
    {
        EtapaProcesso etapa = new ModeloDeEtapa("Prova") { Recursos = [RecursoModelo.AoAto(Guid.CreateVersion7())] }.Adotada();
        OrigemNoDocumento origem = parteRecusada is null ? OrigemNoDocumento.Identidade : ComPartesRecusadas(parteRecusada);

        string[] codigos = [.. EtapasDoProcesso.Das([etapa], origem).RecusasDasDeclaracoes().Select(static recusa => recusa.Error.Code)];

        codigos.Should().Equal(julgada ? ["EtapaProcesso.AncoraNaoEhProdutoPreliminarDaEtapa"] : []);
    }

    [Fact(DisplayName = "O item da etapa humana sem banca fica pendente, e não aprovado, quando a lista das bancas da etapa tem parte recusada")]
    public void ItemDaEtapaHumanaSemBanca_ComParteRecusadaNasBancas_FicaPendente()
    {
        EtapaProcesso[] etapas = [new ModeloDeEtapa("Redação") { Ordem = 1 }.Humana().Adotada()];

        ItemDaBanca(EtapasDoProcesso.Das(etapas)).Ok.Should().BeTrue();
        ItemDaBanca(EtapasDoProcesso.Das(etapas, ComPartesRecusadas("etapas[0].bancas"))).Ok.Should().BeFalse();
    }

    [Fact(DisplayName = "A etapa humana sem banca e sem parte recusada continua reprovada")]
    public void ItemDaEtapaHumanaSemBanca_SemBancas_ContinuaReprovado()
    {
        EtapaProcesso etapa = (new ModeloDeEtapa("Redação") { Ordem = 1 }.Humana() with { Bancas = [] }).Adotada();

        ItemDaBanca(EtapasDoProcesso.Das([etapa])).Ok.Should().BeFalse();
    }

    [Fact(DisplayName = "O recurso sem banca de análise não é julgado na etapa cuja lista das bancas ou dos recursos tem parte recusada, nem na que a fase com lista recusada julgaria")]
    public void RecursoSemBanca_ComParteRecusadaNaEtapaOuNaFase_NaoEJulgado()
    {
        EtapaProcesso[] etapas = [new ModeloDeEtapa("Prova") { Ordem = 1, FaseCodigo = "RESULTADO", EmiteParecerIndividual = true }.ComRecurso().Adotada()];
        CronogramaDoProcesso fase = CronogramaDoProcesso.Do([new ModeloDeFase("RESULTADO", 1).Janela(1, 5).Adotada()]);
        CronogramaDoProcesso faseComListaRecusada = CronogramaDoProcesso.Do([new ModeloDeFase("RESULTADO", 1).Janela(1, 5).Adotada()], ComPartesRecusadas("fases[0].bancasRequeridas"));

        QuemJulgaORecurso.SemBanca(fase, EtapasDoProcesso.Das(etapas)).Should().ContainSingle();
        QuemJulgaORecurso.SemBanca(fase, EtapasDoProcesso.Das(etapas, ComPartesRecusadas("etapas[0].bancas"))).Should().BeEmpty();
        QuemJulgaORecurso.SemBanca(fase, EtapasDoProcesso.Das(etapas, ComPartesRecusadas("etapas[0].recursos"))).Should().BeEmpty();
        QuemJulgaORecurso.SemBanca(faseComListaRecusada, EtapasDoProcesso.Das(etapas)).Should().BeEmpty();
    }

    private static ItemConformidade ItemDaBanca(EtapasDoProcesso etapas) =>
        etapas.ItensDaAvaliacao(CitacoesDeNota.Nenhuma).Single(static item => item.Codigo == "etapa_humana_sem_banca");
}
