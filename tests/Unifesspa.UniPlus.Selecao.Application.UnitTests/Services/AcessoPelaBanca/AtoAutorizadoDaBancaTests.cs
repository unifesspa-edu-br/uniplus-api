namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

/// <summary>
/// O ato da banca leva a versão que o resolveu e a unidade da fase nessa versão: uma retificação publicada depois da
/// preparação resolve outra banca, ou nenhuma.
/// </summary>
public sealed class AtoAutorizadoDaBancaTests
{
    private const string Fase = "HOMOLOGACAO";
    private const string Edicao = "2026";

    private readonly EtapaProcesso _etapaDaNota = EtapaDaNota();

    private static ConfiguracaoVigente Vigente(ConfiguracaoPublicada configuracao, Guid? versaoId = null) => new(
        versaoId ?? Guid.CreateVersion7(), 1, configuracao,
        DadosEdital.Criar("001/2026", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(30), Guid.CreateVersion7()).Value!,
        new Dictionary<string, TipoDeAtoCongelado>());

    private AtoAutorizadoDaBanca? Resolver(ConfiguracaoVigente vigente, string edicao = Edicao) =>
        AtoAutorizadoDaBanca.DaConsultaAoInep(vigente, _etapaDaNota.Id, edicao);

    [Fact]
    public void RecusaPorConfiguracaoAlterada_VersaoIgual_NaoRecusa()
    {
        ConfiguracaoVigente vigente = Vigente(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao")])], _etapaDaNota));
        AtoAutorizadoDaBanca ato = Resolver(vigente)!;

        ato.RecusaPorConfiguracaoAlterada(vigente.VersaoConfiguracaoId).Should().BeNull();
    }

    [Fact]
    public void RecusaPorConfiguracaoAlterada_VersaoDiferente_RecusaConfiguracaoMudou()
    {
        ConfiguracaoVigente vigente = Vigente(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao")])], _etapaDaNota));
        AtoAutorizadoDaBanca ato = Resolver(vigente)!;

        ato.RecusaPorConfiguracaoAlterada(Guid.NewGuid()).Should().Be(AtoAutorizadoDaBanca.ConfiguracaoMudou);
    }

    [Fact(DisplayName = "O ato leva a versão, a fase com a unidade dela e os vínculos da banca da fase")]
    public void UmaBancaNaFase_LevaVersaoUnidadeEVinculos()
    {
        BancaRequerida banca = BancaDeHomologacao("homologacao");
        FaseCronograma fase = FaseQueConfirmaOInep(Fase, 1, 2026, [banca]);
        ConfiguracaoVigente vigente = Vigente(Configuracao([fase], _etapaDaNota));

        AtoAutorizadoDaBanca ato = Resolver(vigente)!;

        ato.VersaoConfiguracaoId.Should().Be(vigente.VersaoConfiguracaoId);
        ato.Fase.Should().Be(new UnidadeDaFase(fase.Id, UnidadesDeTeste.Ceps.OrigemId));
        ato.Vinculos.FaseId.Should().Be(fase.Id);
        ato.Vinculos.BancaId.Should().Be(banca.Id);
        ato.Vinculos.EtapaId.Should().BeNull();
    }

    [Fact(DisplayName = "A banca da etapa leva a etapa nos vínculos")]
    public void BancaDaEtapa_LevaAEtapa()
    {
        BancaDaEtapa banca = BancaDeHomologacaoNaEtapa("homologacao_da_etapa");
        EtapaProcesso etapaDaBanca = Etapa("analise", "ANALISE", notaDeOrigemNoEnem: false, Fase, [banca]);
        ConfiguracaoVigente vigente = Vigente(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [])], _etapaDaNota, etapaDaBanca));

        AtoAutorizadoDaBanca ato = Resolver(vigente)!;

        ato.Vinculos.BancaId.Should().Be(banca.Id);
        ato.Vinculos.EtapaId.Should().Be(etapaDaBanca.Id);
    }

    [Fact(DisplayName = "A unidade é a da fase na versão, mesmo quando outra unidade conduz outra fase")]
    public void UnidadeEDaFaseDaBanca()
    {
        FaseCronograma fase = FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao")], unidade: UnidadesDeTeste.Cga);
        FaseCronograma outra = FaseQueConfirmaOInep("HOMOLOGACAO_FINAL", 2, 2025, [BancaDeHomologacao("homologacao_b")], unidade: UnidadesDeTeste.Ceps);

        Resolver(Vigente(Configuracao([fase, outra], _etapaDaNota)))!.Fase.UnidadeId.Should().Be(UnidadesDeTeste.Cga.OrigemId);
    }

    [Fact(DisplayName = "A fase sem unidade deixa o ato sem contexto")]
    public void FaseSemUnidade_NaoResolve() =>
        Resolver(Vigente(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao")], semUnidade: true)], _etapaDaNota))).Should().BeNull();

    [Fact(DisplayName = "A edição sem fase que confirme o INEP deixa o ato sem contexto")]
    public void EdicaoSemFase_NaoResolve() =>
        Resolver(Vigente(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao")])], _etapaDaNota)), "2025").Should().BeNull();

    [Fact(DisplayName = "A edição em duas fases deixa o ato sem contexto")]
    public void EdicaoEmDuasFases_NaoResolve()
    {
        FaseCronograma primeira = FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao_a")]);
        FaseCronograma segunda = FaseQueConfirmaOInep("HOMOLOGACAO_FINAL", 2, 2026, [BancaDeHomologacao("homologacao_b")]);

        Resolver(Vigente(Configuracao([primeira, segunda], _etapaDaNota))).Should().BeNull();
    }

    [Fact(DisplayName = "A ambiguidade entre bancas deixa o ato sem contexto")]
    public void Ambiguidade_NaoResolve() =>
        Resolver(Vigente(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeHomologacao("homologacao_a"), BancaDeHomologacao("homologacao_b")])], _etapaDaNota))).Should().BeNull();

    [Fact(DisplayName = "A versão retificada depois da preparação resolve pela própria configuração, e o ato leva a versão dela")]
    public void VersaoRetificada_ResolveOutraBancaEOutraVersao()
    {
        BancaRequerida antes = BancaDeHomologacao("homologacao_a");
        BancaRequerida depois = BancaDeHomologacao("homologacao_b");
        ConfiguracaoVigente preparada = Vigente(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [antes])], _etapaDaNota));
        ConfiguracaoVigente retificada = Vigente(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [depois])], _etapaDaNota));
        ConfiguracaoVigente ambigua = Vigente(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [antes, depois])], _etapaDaNota));

        Resolver(preparada)!.Vinculos.BancaId.Should().Be(antes.Id);
        Resolver(retificada)!.Vinculos.BancaId.Should().Be(depois.Id);
        Resolver(retificada)!.VersaoConfiguracaoId.Should().NotBe(Resolver(preparada)!.VersaoConfiguracaoId);
        Resolver(ambigua).Should().BeNull();
    }

    [Fact(DisplayName = "Os contextos elegíveis são um por banca de fase que consulta o INEP, cada um com a unidade da própria fase")]
    public void Contextos_UmPorBancaComAUnidadeDaFase()
    {
        FaseCronograma primeira = FaseQueConfirmaOInep(Fase, 1, 2025, [BancaDeHomologacao("homologacao_a")], unidade: UnidadesDeTeste.Ceps);
        FaseCronograma segunda = FaseQueConfirmaOInep("HOMOLOGACAO_FINAL", 2, 2026, [BancaDeHomologacao("homologacao_b")], unidade: UnidadesDeTeste.Cga);
        ConfiguracaoVigente vigente = Vigente(Configuracao([primeira, segunda], _etapaDaNota));

        IReadOnlyList<AtoAutorizadoDaBanca> contextos = AtoAutorizadoDaBanca.ContextosDaConsultaAoInep(vigente);

        contextos.Select(ato => (ato.Fase.FaseId, ato.Fase.UnidadeId)).Should().Equal(
            (primeira.Id, UnidadesDeTeste.Ceps.OrigemId), (segunda.Id, UnidadesDeTeste.Cga.OrigemId));
        contextos.Should().OnlyContain(ato => ato.VersaoConfiguracaoId == vigente.VersaoConfiguracaoId);
    }

    [Fact(DisplayName = "Os contextos elegíveis deixam de fora a fase ambígua e a fase sem unidade")]
    public void Contextos_SemAAmbiguaENemASemUnidade()
    {
        FaseCronograma resolvida = FaseQueConfirmaOInep(Fase, 1, 2025, [BancaDeHomologacao("homologacao_a")]);
        FaseCronograma ambigua = FaseQueConfirmaOInep("HOMOLOGACAO_B", 2, 2026, [BancaDeHomologacao("homologacao_b"), BancaDeHomologacao("homologacao_c")]);
        FaseCronograma semUnidade = FaseQueConfirmaOInep("HOMOLOGACAO_C", 3, 2027, [BancaDeHomologacao("homologacao_d")], semUnidade: true);

        AtoAutorizadoDaBanca.ContextosDaConsultaAoInep(Vigente(Configuracao([resolvida, ambigua, semUnidade], _etapaDaNota)))
            .Select(ato => ato.Fase.FaseId).Should().Equal(resolvida.Id);
    }
    [Fact]
    public void DaHomologacao_BancaDaFase_LevaVinculosEVersao()
    {
        BancaRequerida banca = BancaDeHomologacao("homologacao");
        FaseCronograma fase = FaseQueConfirmaOInep(Fase, 1, 2026, [banca]);
        ConfiguracaoVigente vigente = Vigente(Configuracao([fase], _etapaDaNota));

        AtoAutorizadoDaBanca ato = AtoAutorizadoDaBanca.DaHomologacao(vigente, fase.Id, banca.Id)!;

        ato.Vinculos.BancaId.Should().Be(banca.Id);
        ato.Vinculos.EtapaId.Should().BeNull();
        ato.TipoFaseOrigemId.Should().Be(fase.TipoFaseOrigemId);
        ato.VersaoConfiguracaoId.Should().Be(vigente.VersaoConfiguracaoId);
    }

    [Fact]
    public void DaHomologacao_BancaDaEtapa_LevaEtapa()
    {
        BancaDaEtapa banca = BancaDeHomologacaoNaEtapa("homologacao_etapa");
        FaseCronograma fase = FaseQueConfirmaOInep(Fase, 1, 2026, []);
        EtapaProcesso etapa = Etapa("analise", "ANALISE", false, Fase, [banca]);
        ConfiguracaoVigente vigente = Vigente(Configuracao([fase], _etapaDaNota, etapa));

        AtoAutorizadoDaBanca.DaHomologacao(vigente, fase.Id, banca.Id)!.Vinculos.EtapaId.Should().Be(etapa.Id);
    }

    [Fact]
    public void DaHomologacao_FaseOuBancaNaoCorrespondem_ResultadoNulo()
    {
        BancaRequerida banca = BancaDeHomologacao("homologacao");
        FaseCronograma fase = FaseQueConfirmaOInep(Fase, 1, 2026, [banca]);
        FaseCronograma outra = FaseQueConfirmaOInep("OUTRA", 2, 2026, []);
        ConfiguracaoVigente vigente = Vigente(Configuracao([fase, outra], _etapaDaNota));

        AtoAutorizadoDaBanca.DaHomologacao(vigente, Guid.NewGuid(), banca.Id).Should().BeNull();
        AtoAutorizadoDaBanca.DaHomologacao(vigente, outra.Id, banca.Id).Should().BeNull();
        AtoAutorizadoDaBanca.DaHomologacao(vigente, fase.Id, Guid.NewGuid()).Should().BeNull();
    }

    [Fact]
    public void DaHomologacao_FaseSemUnidade_ResultadoNulo()
    {
        BancaRequerida banca = BancaDeHomologacao("homologacao");
        FaseCronograma fase = FaseQueConfirmaOInep(Fase, 1, 2026, [banca], semUnidade: true);
        ConfiguracaoVigente vigente = Vigente(Configuracao([fase], _etapaDaNota));

        AtoAutorizadoDaBanca.DaHomologacao(vigente, fase.Id, banca.Id).Should().BeNull();
    }

    [Fact]
    public void ContextosDaHomologacao_BancasDaFaseEDaEtapa_RetornaAmbas()
    {
        BancaRequerida bancaDaFase = BancaDeHomologacao("homologacao_fase");
        BancaDaEtapa bancaDaEtapa = BancaDeHomologacaoNaEtapa("homologacao_etapa");
        FaseCronograma fase = FaseQueConfirmaOInep(Fase, 1, 2026, [bancaDaFase]);
        EtapaProcesso etapa = Etapa("analise", "ANALISE", false, Fase, [bancaDaEtapa]);
        ConfiguracaoVigente vigente = Vigente(Configuracao([fase], _etapaDaNota, etapa));

        AtoAutorizadoDaBanca.ContextosDaHomologacao(vigente).Select(ato => ato.Vinculos.BancaId)
            .Should().BeEquivalentTo([bancaDaFase.Id, bancaDaEtapa.Id]);
    }

    [Fact]
    public void DaHomologacao_BancaDeOutraFinalidade_ResultadoNulo()
    {
        BancaRequerida banca = BancaRequerida.Criar(Chave("documental"),
            TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), [], BancasDeTeste.Regra());
        FaseCronograma fase = FaseQueConfirmaOInep(Fase, 1, 2026, [banca]);
        ConfiguracaoVigente vigente = Vigente(Configuracao([fase], _etapaDaNota));

        AtoAutorizadoDaBanca.DaHomologacao(vigente, fase.Id, banca.Id).Should().BeNull();
    }

    [Fact]
    public void DaHomologacao_FaseSemRegra_ResultadoNulo()
    {
        BancaRequerida banca = BancaDeHomologacao("homologacao");
        FaseCronograma fase = FaseCronograma.Criar(Chave("fase_sem_regra"),
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), Fase, OrigemDataFase.NaExecucao,
                agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(1, null, null, UnidadesDeTeste.Ceps), new PublicacoesDaFase([], null), [banca]).Value!;
        ConfiguracaoVigente vigente = Vigente(Configuracao([fase], _etapaDaNota));

        AtoAutorizadoDaBanca.DaHomologacao(vigente, fase.Id, banca.Id).Should().BeNull();
        AtoAutorizadoDaBanca.ContextosDaHomologacao(vigente).Should().BeEmpty();
    }

}
