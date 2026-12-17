namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

/// <summary>A banca que consulta o INEP vem da fase que confirma o INEP na edição; sem fase, com mais de uma ou sem uma só banca, não há banca.</summary>
public sealed class ResolvedorDaBancaDaConsultaDoInepTests
{
    private const string Fase = "HOMOLOGACAO";
    private const string Edicao = "2026";

    private readonly EtapaProcesso _etapaDaNota = EtapaDaNota();

    private BancaDaConsultaDoInepResolvida? Resolver(ConfiguracaoPublicada configuracao, string edicao = Edicao) =>
        ResolvedorDaBancaDaConsultaDoInep.Resolver(configuracao, _etapaDaNota.Id, edicao);

    [Fact(DisplayName = "A fase com uma só banca de homologação devolve a banca e a fase, sem etapa")]
    public void UmaBancaNaFase_Resolve()
    {
        BancaRequerida banca = BancaDeHomologacao("homologacao");
        FaseCronograma fase = FaseQueConfirmaOInep(Fase, 1, 2026, [banca]);

        BancaDaConsultaDoInepResolvida? resolvida = Resolver(Configuracao([fase], _etapaDaNota));

        resolvida.Should().Be(new BancaDaConsultaDoInepResolvida(banca.Id, fase.Id, null));
    }

    [Fact(DisplayName = "A banca só da etapa da fase devolve também a etapa dela")]
    public void UmaBancaSoNaEtapa_ResolveComAEtapa()
    {
        BancaDaEtapa banca = BancaDeHomologacaoNaEtapa("homologacao_da_etapa");
        EtapaProcesso etapaDaBanca = Etapa("analise", "ANALISE", notaDeOrigemNoEnem: false, Fase, [banca]);
        FaseCronograma fase = FaseQueConfirmaOInep(Fase, 1, 2026, []);

        BancaDaConsultaDoInepResolvida? resolvida = Resolver(Configuracao([fase], _etapaDaNota, etapaDaBanca));

        resolvida.Should().Be(new BancaDaConsultaDoInepResolvida(banca.Id, fase.Id, etapaDaBanca.Id));
    }

    [Fact(DisplayName = "A edição que nenhuma fase confirma no INEP fica sem banca")]
    public void EdicaoSemFase_NaoResolve() =>
        Resolver(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao")])], _etapaDaNota), "2025").Should().BeNull();

    [Fact(DisplayName = "A edição que duas fases confirmam no INEP fica sem banca")]
    public void EdicaoEmDuasFases_NaoResolve()
    {
        FaseCronograma primeira = FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao_a")]);
        FaseCronograma segunda = FaseQueConfirmaOInep("HOMOLOGACAO_FINAL", 2, 2026, [BancaDeHomologacao("homologacao_b")]);

        Resolver(Configuracao([primeira, segunda], _etapaDaNota)).Should().BeNull();
    }

    [Fact(DisplayName = "A edição de uma só das duas fases resolve a banca dessa fase")]
    public void DuasFasesComEdicoesDiferentes_ResolveCadaUmaNaSua()
    {
        BancaRequerida bancaDaSegunda = BancaDeHomologacao("homologacao_b");
        FaseCronograma primeira = FaseQueConfirmaOInep(Fase, 1, 2025, [BancaDeHomologacao("homologacao_a")]);
        FaseCronograma segunda = FaseQueConfirmaOInep("HOMOLOGACAO_FINAL", 2, 2026, [bancaDaSegunda]);

        Resolver(Configuracao([primeira, segunda], _etapaDaNota))!.Should().Be(new BancaDaConsultaDoInepResolvida(bancaDaSegunda.Id, segunda.Id, null));
    }

    [Fact(DisplayName = "Duas bancas de homologação sem indicação no resultado ficam sem banca")]
    public void DuasBancasSemIndicacao_NaoResolve()
    {
        FaseCronograma fase = FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao_a"), BancaDeHomologacao("homologacao_b")]);

        Resolver(Configuracao([fase], _etapaDaNota)).Should().BeNull();
    }

    [Fact(DisplayName = "Duas bancas com o resultado indicando uma só resolvem a indicada")]
    public void DuasBancasUmaIndicada_ResolveAIndicada()
    {
        BancaRequerida indicada = BancaDeHomologacao("homologacao_b");
        FaseCronograma fase = FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao_a"), indicada], ProdutoIndicando("homologacao_b"));

        Resolver(Configuracao([fase], _etapaDaNota)).Should().Be(new BancaDaConsultaDoInepResolvida(indicada.Id, fase.Id, null));
    }

    [Fact(DisplayName = "A fase sem banca de homologação fica sem banca")]
    public void SemBanca_NaoResolve() =>
        Resolver(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [])], _etapaDaNota)).Should().BeNull();

    [Fact(DisplayName = "A etapa que não é da configuração fica sem banca")]
    public void EtapaDeOutraConfiguracao_NaoResolve()
    {
        FaseCronograma fase = FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao")]);

        ResolvedorDaBancaDaConsultaDoInep.Resolver(Configuracao([fase], _etapaDaNota), Guid.CreateVersion7(), Edicao).Should().BeNull();
    }

    [Theory(DisplayName = "O código da edição que não é um ano fica sem banca")]
    [InlineData("")]
    [InlineData("ENEM 2026")]
    [InlineData("-2026")]
    [InlineData("+2026")]
    public void EdicaoQueNaoEUmAno_NaoResolve(string edicao) =>
        Resolver(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao")])], _etapaDaNota), edicao).Should().BeNull();

    [Fact(DisplayName = "A lista dos contextos traz a banca de cada fase que consulta o INEP e deixa de fora a fase ambígua")]
    public void DasFasesQueConsultamOInep_TrazSoAsResolvidas()
    {
        BancaRequerida bancaDaPrimeira = BancaDeHomologacao("homologacao_a");
        FaseCronograma primeira = FaseQueConfirmaOInep(Fase, 1, 2025, [bancaDaPrimeira]);
        FaseCronograma ambigua = FaseQueConfirmaOInep("HOMOLOGACAO_FINAL", 2, 2026, [BancaDeHomologacao("homologacao_b"), BancaDeHomologacao("homologacao_c")]);

        IReadOnlyList<BancaDaConsultaDoInepResolvida> contextos =
            ResolvedorDaBancaDaConsultaDoInep.DasFasesQueConsultamOInep(Configuracao([primeira, ambigua], _etapaDaNota));

        contextos.Should().Equal(new BancaDaConsultaDoInepResolvida(bancaDaPrimeira.Id, primeira.Id, null));
    }

    [Fact(DisplayName = "A lista dos contextos fica vazia quando nenhuma fase confirma o INEP")]
    public void DasFasesQueConsultamOInep_SemFase_Vazia() =>
        ResolvedorDaBancaDaConsultaDoInep.DasFasesQueConsultamOInep(Configuracao([], _etapaDaNota)).Should().BeEmpty();
}
