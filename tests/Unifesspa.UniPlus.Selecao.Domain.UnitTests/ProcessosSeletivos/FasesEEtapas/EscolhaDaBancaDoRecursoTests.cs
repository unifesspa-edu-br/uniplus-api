namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.RecursosParaQuemJulga;

/// <summary>A que bancas o recurso pode ir pelo que o edital declara. Fora de chamada, só com exatamente uma ele é encaminhado sozinho.</summary>
public sealed class EscolhaDaBancaDoRecursoTests
{
    private const string Codigo = "HABILITACAO";
    private const TipoMotivoDeDecisao Heteroidentificacao = TipoMotivoDeDecisao.Heteroidentificacao;

    private static readonly ProcedimentoDeRecursoDeclarado[] DaHeteroidentificacao = [Procedimento(Heteroidentificacao)];

    private static readonly string[] Ofertadas = ["AC", "LB_PPI"];

    private const string ModalidadeDaPessoa = "LB_PPI";

    private readonly BancaRequerida _dedicada = DaFase(TipoDeBanca.AnaliseDeRecursos, "recursos_1");
    private readonly BancaRequerida _outraDedicada = DaFase(TipoDeBanca.AnaliseDeRecursos, "recursos_2");
    private readonly BancaRequerida _avaliadora = DaFase(TipoDeBanca.Heteroidentificacao, "hetero_1");
    private readonly BancaRequerida _outraAvaliadora = DaFase(TipoDeBanca.Heteroidentificacao, "hetero_2");

    [Fact(DisplayName = "Contra a decisão da fase, vai à banca de recursos dela, e a avaliadora fica de fora")]
    public void DecisaoDaFase_ComDedicada_VaiADedicada() =>
        PossiveisContraAFase(_avaliadora, _dedicada).Should().Equal(_dedicada.Id);

    [Fact(DisplayName = "Sem banca de recursos, a única avaliadora do item julga o recurso")]
    public void DecisaoDaFase_SemDedicada_VaiAUnicaAvaliadora() =>
        PossiveisContraAFase(_avaliadora).Should().Equal(_avaliadora.Id);

    [Fact(DisplayName = "Contra a decisão da etapa, vai à banca de recursos da etapa, mesmo que a fase tenha a sua")]
    public void DecisaoDaEtapa_ComDedicadaNaEtapaENaFase_VaiADaEtapa()
    {
        BancaDaEtapa daEtapa = BancasDeTeste.DeRecursosDaEtapa();
        EtapaProcesso etapa = EtapaComRecurso("Entrevista", Codigo, DaHeteroidentificacao, false, daEtapa).Criar();

        Possiveis(new ModeloDeFase(Codigo, 1) { Bancas = [_dedicada] }.Criar(), Da(etapa), etapa).Should().Equal(daEtapa.Id);
    }

    [Fact(DisplayName = "A decisão da etapa continua sendo da etapa quando é a fase que abre o recurso")]
    public void DecisaoDaEtapa_ComRecursoAbertoPelaFase_VaiADaEtapa()
    {
        BancaDaEtapa daEtapa = BancasDeTeste.DeRecursosDaEtapa();
        ModeloDeEtapa decide = EtapaNaFase(Codigo) with { Bancas = [NaEtapa(Avaliadora(TipoDeBanca.Heteroidentificacao, false, Heteroidentificacao)), daEtapa] };
        EtapaProcesso etapa = decide.Criar();

        Possiveis(FaseComRecurso(Codigo, DaHeteroidentificacao, false, _dedicada).Criar(), Da(etapa), etapa).Should().Equal(daEtapa.Id);
    }

    [Fact(DisplayName = "As avaliadoras da decisão são as bancas que avaliaram o item, sem a banca de recursos que o julga")]
    public void Avaliadoras_DaDecisaoDaFase()
    {
        FaseCronograma fase = FaseComRecurso(Codigo, DaHeteroidentificacao, false, _avaliadora, _outraAvaliadora, _dedicada).Criar();

        AvaliadorasDe(fase, Contestada(LugarDaDecisao.DaFase(fase.TipoFaseOrigemId)))
            .Should().BeEquivalentTo([_avaliadora.Id, _outraAvaliadora.Id]);
    }

    [Fact(DisplayName = "A homologação das inscrições é avaliada pela banca de homologação da fase, mesmo com banca de recursos")]
    public void Avaliadoras_DaHomologacao()
    {
        BancaRequerida daHomologacao = BancasDeTeste.DaHomologacaoDasInscricoesDaFase();
        FaseCronograma fase = FaseCronograma.Criar(
            Chave("fase"),
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "RESULTADO_FINAL", OrigemDataFase.NoEdital, agrupaEtapas: true,
                permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(1, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(30), UnidadesDeTeste.Ceps),
            HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologaComRecurso(),
            bancasRequeridas: [daHomologacao, BancasDeTeste.DeRecursosDaFase()]).Value!;

        AvaliadorasDe(fase, DecisaoContestada.Criar(LugarDaDecisao.DaFase(fase.TipoFaseOrigemId),
                TipoMotivoDeDecisao.HomologacaoDasInscricoes, alvo: null, chamadaId: Guid.CreateVersion7()))
            .Should().Equal(daHomologacao.Id);
    }

    [Fact(DisplayName = "Decisão que nenhum item tomou não tem avaliadora")]
    public void Avaliadoras_DecisaoQueNaoCorresponde()
    {
        FaseCronograma fase = FaseComRecurso(Codigo, DaHeteroidentificacao, false, _avaliadora, _dedicada).Criar();

        AvaliadorasDe(fase, Contestada(LugarDaDecisao.DaFase(Guid.CreateVersion7()))).Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem item com a mesma fase, o mesmo tipo e o mesmo alvo, nenhuma banca é possível")]
    public void DecisaoQueNaoCorresponde_NaoTemBanca()
    {
        FaseCronograma fase = FaseComRecurso(Codigo, DaHeteroidentificacao, false, _dedicada).Criar();
        LugarDaDecisao lugar = LugarDaDecisao.DaFase(fase.TipoFaseOrigemId);

        Possiveis(fase, Contestada(LugarDaDecisao.DaFase(Guid.CreateVersion7()))).Should().BeEmpty();
        Possiveis(fase, Contestada(LugarDaDecisao.DaEtapa(Guid.CreateVersion7()))).Should().BeEmpty();
        Possiveis(fase, DecisaoContestada.Criar(lugar, TipoMotivoDeDecisao.AnaliseDocumental, alvo: null, chamadaId: null)).Should().BeEmpty();
        Possiveis(fase, DecisaoContestada.Criar(lugar, Heteroidentificacao, AlvoDoProcedimentoDeRecurso.DoItem(Guid.CreateVersion7()), chamadaId: null))
            .Should().BeEmpty();
    }

    [Fact(DisplayName = "Com duas bancas de recursos da mesma função, as duas são possíveis e o recurso aguarda")]
    public void DuasDedicadas_AsDuasSaoPossiveis() =>
        PossiveisContraAFase(_avaliadora, _dedicada, _outraDedicada).Should().BeEquivalentTo([_dedicada.Id, _outraDedicada.Id]);

    [Fact(DisplayName = "Com duas avaliadoras em paralelo e sem banca de recursos, as duas são possíveis e o recurso aguarda")]
    public void DuasAvaliadoras_AsDuasSaoPossiveis() =>
        PossiveisContraAFase(_avaliadora, _outraAvaliadora).Should().BeEquivalentTo([_avaliadora.Id, _outraAvaliadora.Id]);

    [Fact(DisplayName = "O impedimento declarado por uma das avaliadoras em paralelo não manda o recurso à outra, que pode ter avaliado a pessoa")]
    public void DuasAvaliadoras_ComImpedimentoEmUma_AsDuasContinuamPossiveis()
    {
        _avaliadora.DeclararImpedimentoDeQuemAvaliou(true);

        PossiveisContraAFase(_avaliadora, _outraAvaliadora).Should().HaveCount(2);
    }

    [Fact(DisplayName = "A única banca que impede quem avaliou de julgar não é possível sem saber quem avaliou a pessoa")]
    public void UnicaBancaComImpedimento_NaoEPossivel()
    {
        _dedicada.DeclararImpedimentoDeQuemAvaliou(true);

        PossiveisContraAFase(_avaliadora, _dedicada).Should().BeEmpty();
    }

    [Fact(DisplayName = "A única banca da etapa que impede quem avaliou de julgar também não é possível sem saber quem avaliou a pessoa")]
    public void UnicaBancaDaEtapaComImpedimento_NaoEPossivel()
    {
        BancaDaEtapa daEtapa = BancasDeTeste.DeRecursosDaEtapa();
        daEtapa.DeclararImpedimentoDeQuemAvaliou(true);
        EtapaProcesso etapa = EtapaComRecurso("Entrevista", Codigo, DaHeteroidentificacao, false, daEtapa).Criar();

        Possiveis(new ModeloDeFase(Codigo, 1).Criar(), Da(etapa), etapa).Should().BeEmpty();
    }

    [Fact(DisplayName = "De duas bancas de recursos, a que declara o impedimento continua possível, porque pode não ter avaliado a pessoa")]
    public void DuasDedicadas_ComImpedimentoEmUma_AsDuasContinuamPossiveis()
    {
        _dedicada.DeclararImpedimentoDeQuemAvaliou(true);
        _outraDedicada.DeclararImpedimentoDeQuemAvaliou(false);

        PossiveisContraAFase(_dedicada, _outraDedicada).Should().BeEquivalentTo([_dedicada.Id, _outraDedicada.Id]);
    }

    [Fact(DisplayName = "De duas bancas de recursos, a que só atende certas modalidades continua possível, porque a pessoa pode ser de uma delas")]
    public void DuasDedicadas_ComFiltroDeModalidadeEmUma_AsDuasContinuamPossiveis()
    {
        FaseCronograma fase = FaseComRecurso(Codigo, DaHeteroidentificacao, false, _dedicada, _outraDedicada).Criar();

        PossiveisSoComAmplaConcorrenciaNa(_dedicada, fase).Should().BeEquivalentTo([_dedicada.Id, _outraDedicada.Id]);
    }

    [Fact(DisplayName = "A banca da decisão tomada em uma chamada não se escolhe sem a pessoa")]
    public void BancasPossiveis_ComDecisaoDeUmaChamada_Recusa()
    {
        FaseCronograma fase = FaseComRecurso(Codigo, DaHeteroidentificacao, false, _dedicada).Criar();

        Action escolher = () => Possiveis(fase, DaChamada(LugarDaDecisao.DaFase(fase.TipoFaseOrigemId)));

        escolher.Should().Throw<ArgumentException>();
    }

    [Fact(DisplayName = "Na chamada, contra a decisão da etapa, vai à banca de recursos da etapa antes da banca da fase")]
    public void DecisaoDeUmaChamada_ComBancaNaEtapaENaFase_VaiADaEtapa()
    {
        BancaDaEtapa daEtapa = BancasDeTeste.DeRecursosDaEtapa();
        EtapaProcesso etapa = EtapaComRecurso("Entrevista", Codigo, DaHeteroidentificacao, false, daEtapa).Criar();
        FaseCronograma fase = new ModeloDeFase(Codigo, 1) { Bancas = [_dedicada] }.Criar();

        QueAtendem(fase, DaChamada(LugarDaDecisao.DaEtapa(etapa.Id)), [], etapa).Should().Equal(daEtapa.Id);
    }

    [Fact(DisplayName = "Na chamada, sem banca de recursos na etapa, a decisão dela vai à banca de recursos da fase")]
    public void DecisaoDeUmaChamada_SemBancaNaEtapa_VaiADaFase()
    {
        EtapaProcesso etapa = EtapaComRecurso("Entrevista", Codigo, DaHeteroidentificacao, false).Criar();
        FaseCronograma fase = new ModeloDeFase(Codigo, 1) { Bancas = [_dedicada] }.Criar();

        QueAtendem(fase, DaChamada(LugarDaDecisao.DaEtapa(etapa.Id)), [], etapa).Should().Equal(_dedicada.Id);
    }

    [Fact(DisplayName = "Na chamada, de duas bancas que atendem modalidades diferentes, fica só a da modalidade da pessoa")]
    public void DecisaoDeUmaChamada_BancasDeModalidadesDiferentes_FicaADaPessoa() =>
        QueAtendemNaFase([Atende(_dedicada.Chave, "AC"), Atende(_outraDedicada.Chave, ModalidadeDaPessoa)], _dedicada, _outraDedicada)
            .Should().Equal(_outraDedicada.Id);

    [Fact(DisplayName = "Na chamada, duas bancas que atendem a modalidade da pessoa voltam as duas")]
    public void DecisaoDeUmaChamada_DuasBancasDaMesmaModalidade_VoltamAsDuas() =>
        QueAtendemNaFase(
                [Atende(_dedicada.Chave, ModalidadeDaPessoa), Atende(_outraDedicada.Chave, ModalidadeDaPessoa)], _dedicada, _outraDedicada)
            .Should().BeEquivalentTo([_dedicada.Id, _outraDedicada.Id]);

    [Fact]
    public void QueAtendemAPessoa_ComDoisTipos_OrdenaPeloCodigoEDepoisPelaPosicaoNoTipo()
    {
        BancaDeclarada segunda = new(0, 2, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), null);
        BancaDeclarada outroTipo = new(0, 1, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Heteroidentificacao), null);
        BancaDeclarada primeira = new(1, 1, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), null);

        EscolhaDaBancaDoRecurso.QueAtendemAPessoa(
            new(ConfiguracaoPublicadaDeTeste.Localidade, null, []), new([], [], null), ModalidadeDaPessoa,
            new HashSet<BancaDeclarada> { outroTipo, segunda, primeira }).Should().Equal(primeira, segunda, outroTipo);
    }

    [Fact(DisplayName = "Na chamada, a banca que impede quem avaliou de julgar continua na lista")]
    public void DecisaoDeUmaChamada_BancaComImpedimento_ContinuaNaLista()
    {
        _dedicada.DeclararImpedimentoDeQuemAvaliou(true);

        QueAtendemNaFase([], _dedicada).Should().Equal(_dedicada.Id);
    }

    [Fact(DisplayName = "Na chamada, a banca da etapa que não atende a modalidade da pessoa não passa o recurso à banca da fase")]
    public void DecisaoDeUmaChamada_EtapaQueNaoAtende_NaoVaiAFase()
    {
        BancaDaEtapa daEtapa = BancasDeTeste.DeRecursosDaEtapa();
        EtapaProcesso etapa = EtapaComRecurso("Entrevista", Codigo, DaHeteroidentificacao, false, daEtapa).Criar();
        FaseCronograma fase = new ModeloDeFase(Codigo, 1) { Bancas = [_dedicada] }.Criar();

        QueAtendem(fase, DaChamada(LugarDaDecisao.DaEtapa(etapa.Id)), [Atende(daEtapa.Chave, "AC")], etapa).Should().BeEmpty();
    }

    [Fact(DisplayName = "A banca que só atende algumas categorias de candidato não é possível")]
    public void BancaDeAlgumasCategorias_NaoEPossivel()
    {
        BancaRequerida daRenda = BancaRequerida.Criar(
            Chave("renda"), Avaliadora(TipoDeBanca.Heteroidentificacao, false, Heteroidentificacao),
            [CategoriaJulgada.Criar(Guid.CreateVersion7(), "RENDA", "Renda")], BancasDeTeste.Regra());

        PossiveisContraAFase(daRenda).Should().BeEmpty();
    }

    [Fact(DisplayName = "A banca que só atende algumas modalidades da convocação não é possível")]
    public void BancaDeAlgumasModalidades_NaoEPossivel()
    {
        FaseCronograma fase = FaseComRecurso(Codigo, DaHeteroidentificacao, false, _dedicada).Criar();

        PossiveisSoComAmplaConcorrenciaNa(_dedicada, fase).Should().BeEmpty();
    }

    private static IReadOnlyList<Guid> PossiveisSoComAmplaConcorrenciaNa(BancaRequerida banca, FaseCronograma fase) =>
        PossiveisComFiltroNa(banca, fase, "AC");

    private static IReadOnlyList<Guid> PossiveisComFiltroNa(BancaRequerida banca, FaseCronograma fase, params string[] atendidas)
    {
        ConferenciasDasBancasPorChave comFiltro = new([Atende(banca.Chave, atendidas)]);
        return EscolhaDaBancaDoRecurso.BancasPossiveis(
            new(ConfiguracaoPublicadaDeTeste.Localidade, null, [fase], comFiltro), new([], [], null), Ofertadas,
            Contestada(LugarDaDecisao.DaFase(fase.TipoFaseOrigemId)));
    }

    [Fact(DisplayName = "A banca cujo filtro alcança todas as modalidades ofertadas recebe o recurso, porque não exclui ninguém")]
    public void BancaDeTodasAsModalidadesOfertadas_EPossivel()
    {
        FaseCronograma fase = FaseComRecurso(Codigo, DaHeteroidentificacao, false, _dedicada).Criar();

        PossiveisComFiltroNa(_dedicada, fase, "LB_PPI", "AC", "LI_EP").Should().Equal(_dedicada.Id);
    }

    private static IReadOnlyList<Guid> PossiveisContraAFase(params BancaRequerida[] bancas)
    {
        FaseCronograma fase = FaseComRecurso(Codigo, DaHeteroidentificacao, false, bancas).Criar();
        return Possiveis(fase, Contestada(LugarDaDecisao.DaFase(fase.TipoFaseOrigemId)));
    }

    private static IReadOnlySet<Guid> AvaliadorasDe(FaseCronograma fase, DecisaoContestada contestada) =>
        EscolhaDaBancaDoRecurso.AvaliadorasDaDecisao(
            new(ConfiguracaoPublicadaDeTeste.Localidade, null, [fase]), new([], [], null), contestada);

    private static IReadOnlyList<Guid> Possiveis(FaseCronograma fase, DecisaoContestada contestada, params EtapaProcesso[] etapas) =>
        EscolhaDaBancaDoRecurso.BancasPossiveis(
            new(ConfiguracaoPublicadaDeTeste.Localidade, null, [fase]), new(etapas, [], null), Ofertadas, contestada);

    private static IReadOnlyList<Guid> QueAtendemNaFase(ConferenciaDaBancaDeclarada[] conferencias, params BancaRequerida[] bancas)
    {
        FaseCronograma fase = FaseComRecurso(Codigo, DaHeteroidentificacao, false, bancas).Criar();
        return QueAtendem(fase, DaChamada(LugarDaDecisao.DaFase(fase.TipoFaseOrigemId)), conferencias);
    }

    private static IReadOnlyList<Guid> QueAtendem(
        FaseCronograma fase, DecisaoContestada contestada, ConferenciaDaBancaDeclarada[] conferencias, params EtapaProcesso[] etapas) =>
        [.. EscolhaDaBancaDoRecurso.QueAtendemAPessoa(
                new(ConfiguracaoPublicadaDeTeste.Localidade, null, [fase], new(conferencias)), new(etapas, [], null),
                ModalidadeDaPessoa, contestada)
            .Select(static banca => banca.Id)];

    private static ConferenciaDaBancaDeclarada Atende(ChaveLocal chave, params string[] modalidades) =>
        new(chave, [.. modalidades.Select(static codigo => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.CreateVersion7()))], []);

    private static DecisaoContestada DaChamada(LugarDaDecisao lugar) =>
        DecisaoContestada.Criar(lugar, Heteroidentificacao, alvo: null, chamadaId: Guid.CreateVersion7());

    private static DecisaoContestada Da(EtapaProcesso etapa) => Contestada(LugarDaDecisao.DaEtapa(etapa.Id));

    private static DecisaoContestada Contestada(LugarDaDecisao lugar) =>
        DecisaoContestada.Criar(lugar, Heteroidentificacao, alvo: null, chamadaId: null);

    private static BancaRequerida DaFase(TipoDeBanca tipo, string chave) => BancasDeTeste.DaFase(tipo, Chave(chave));

    private static ChaveLocal Chave(string chave) => ChaveLocal.Criar(chave).Value;
}
