namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.RecursosParaQuemJulga;

public sealed class ConferenciaDasDeclaracoesDoRecursoTests
{
    private static BancaRequerida Banca(bool julga)
    {
        RegraDeDeliberacao regra = julga ? Individual() : BancasDeTeste.Regra();
        BancaRequerida banca = BancaRequerida.Criar(ChaveLocal.Criar("banca").Value,
            julga ? TiposDeBancaCopiadosDeTeste.DeRecursos() : TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista), [], regra);
        if (julga) banca.DeclararDistribuicaoDosCadastros(null, "MANUAL", "banca");
        return banca;
    }

    private static RegraDeDeliberacao Individual() => RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
        ModoDeDeliberacao.AtoIndividual.Codigo(), 1, 0, new(null, null, null, null, null))).Value!;

    private static IReadOnlyList<FieldError> Conferir(BancaRequerida banca) => ConferenciaDasDeclaracoesDoRecurso.Conferir(
        Fases(new ModeloDeFase("FASE", 1) { Bancas = [banca] }), Etapas());

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Conferir_JulgamentoIndividual_ExigeFormaDeAtribuicao(bool segundaInstancia, bool declaraForma)
    {
        BancaRequerida banca = segundaInstancia
            ? BancaRequerida.Criar(ChaveLocal.Criar("banca").Value, TiposDeBancaCopiadosDeTeste.DeSegundaInstancia(), [], Banca(true).RegraDeDeliberacao)
            : Banca(true);
        banca.DeclararDistribuicaoDosCadastros(null, declaraForma ? "MANUAL" : null, "banca");
        Conferir(banca).Select(static causa => causa.Error.Code).Should().Equal(
            declaraForma ? [] : [BancaErrorCodes.FormaDeAtribuicaoObrigatoria]);
    }

    [Theory]
    [InlineData(false, "QUEM_AVALIOU", true)]
    [InlineData(false, "SOMENTE_OUTRO_AVALIADOR", true)]
    [InlineData(false, "SEM_PREFERENCIA", false)]
    [InlineData(true, "QUEM_AVALIOU", true)]
    [InlineData(true, "SOMENTE_OUTRO_AVALIADOR", true)]
    [InlineData(true, "SEM_PREFERENCIA", false)]
    public void Conferir_VotacaoOuSegundaInstancia_ConfereCriterio(bool segundaInstancia, string criterio, bool recusado)
    {
        TipoDeBancaCopiado tipo = segundaInstancia ? TiposDeBancaCopiadosDeTeste.DeSegundaInstancia() : TiposDeBancaCopiadosDeTeste.DeRecursos();
        BancaRequerida banca = BancaRequerida.Criar(ChaveLocal.Criar("banca").Value, tipo, [], BancasDeTeste.Regra());
        banca.DeclararDistribuicaoDosCadastros(null, null, "banca", criterio).IsSuccess.Should().BeTrue();
        Conferir(banca).Select(static causa => causa.Error.Code).Should().Equal(
            recusado ? [BancaErrorCodes.CriterioDeAtribuicaoDoRecursoNaoSeAplica] : []);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Conferir_VotacaoOuSegundaInstancia_ConfereRedesignacao(bool segundaInstancia, bool permite)
    {
        TipoDeBancaCopiado tipo = segundaInstancia ? TiposDeBancaCopiadosDeTeste.DeSegundaInstancia() : TiposDeBancaCopiadosDeTeste.DeRecursos();
        BancaRequerida banca = BancaRequerida.Criar(ChaveLocal.Criar("banca").Value, tipo, [], BancasDeTeste.Regra());
        banca.DeclararRedesignacao(null, permite);
        Conferir(banca).Select(static causa => causa.Error.Code).Should().Equal(
            permite ? [BancaErrorCodes.RedesignacaoDeRecursoNaoSeAplica] : []);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData(true)]
    public void Conferir_JulgamentoIndividual_AceitaRedesignacao(bool? permite)
    {
        BancaRequerida banca = Banca(true);
        banca.DeclararRedesignacao(false, permite);
        Conferir(banca).Should().BeEmpty();
    }

    [Theory]
    [InlineData("QUEM_AVALIOU", true, BancaErrorCodes.QuemAvaliouComImpedimento)]
    [InlineData("QUEM_AVALIOU", false, null)]
    [InlineData("SOMENTE_OUTRO_AVALIADOR", true, null)]
    [InlineData("SEM_PREFERENCIA", true, null)]
    public void Conferir_Impedimento_ConfereCriterio(string criterio, bool impede, string? erro)
    {
        BancaRequerida banca = Banca(true);
        banca.DeclararDistribuicaoDosCadastros(null, "MANUAL", "banca", criterio);
        banca.DeclararImpedimentoDeQuemAvaliou(impede);
        Conferir(banca).Select(static causa => causa.Error.Code).Should().Equal(erro is null ? [] : [erro]);
    }

    [Theory]
    [InlineData("QUEM_AVALIOU", BancaQueJulgaORecurso.OutraBancaDaAnalise, BancaErrorCodes.QuemAvaliouComOutraBanca)]
    [InlineData("QUEM_AVALIOU", BancaQueJulgaORecurso.PropriaBanca, null)]
    [InlineData("SEM_PREFERENCIA", BancaQueJulgaORecurso.OutraBancaDaAnalise, null)]
    public void Conferir_BancaDeclarada_ConfereCriterio(string criterio, BancaQueJulgaORecurso julgamento, string? erro)
    {
        BancaRequerida banca = Banca(true);
        banca.DeclararDistribuicaoDosCadastros(null, "MANUAL", "banca", criterio);
        banca.DeclararBancaQueJulgaORecurso(julgamento);
        Conferir(banca).Select(static causa => causa.Error.Code).Should().Equal(erro is null
            ? [BancaErrorCodes.BancaQueJulgaORecursoNaoSeAplica]
            : [erro, BancaErrorCodes.BancaQueJulgaORecursoNaoSeAplica]);
    }

    [Theory]
    [InlineData("QUEM_AVALIOU", BancaErrorCodes.CriterioDeAtribuicaoDoRecursoNaoSeAplica)]
    [InlineData("SOMENTE_OUTRO_AVALIADOR", BancaErrorCodes.CriterioDeAtribuicaoDoRecursoNaoSeAplica)]
    [InlineData("SEM_PREFERENCIA", null)]
    [InlineData(null, null)]
    public void Conferir_BancaQueNaoJulga_ConfereCriterio(string? criterio, string? erro)
    {
        BancaRequerida banca = Banca(false);
        banca.DeclararDistribuicaoDosCadastros(null, null, "banca", criterio);
        Conferir(banca).Select(static causa => causa.Error.Code).Should().Equal(erro is null ? [] : [erro]);
    }

    [Theory]
    [InlineData(true, BancaErrorCodes.RedesignacaoDeRecursoNaoSeAplica)]
    [InlineData(false, null)]
    public void Conferir_BancaQueNaoJulga_ConfereRedesignacao(bool redesignacao, string? erro)
    {
        BancaRequerida banca = Banca(false);
        banca.DeclararRedesignacao(true, redesignacao);
        Conferir(banca).Select(static causa => causa.Error.Code).Should().Equal(erro is null ? [] : [erro]);
    }

    [Theory]
    [InlineData(true, false, null)]
    [InlineData(false, false, null)]
    [InlineData(true, true, BancaErrorCodes.RedesignacaoDeRecursoNaoSeAplica)]
    public void Conferir_BancaDePreAnalise_ConfereRedesignacoes(bool analise, bool recurso, string? erro)
    {
        BancaRequerida banca = BancasDeTeste.DaFase(
            TipoDeBanca.PreAnaliseDocumental, ChaveLocal.Criar("banca").Value, PapelDaBanca.ConfereEPedeReenvio);
        banca.DeclararRedesignacao(analise, recurso);
        banca.PresidenciaPodeRedesignarAnalise.Should().Be(analise);
        Conferir(banca).Select(static causa => causa.Error.Code).Should().Equal(erro is null ? [] : [erro]);
    }

    [Theory]
    [InlineData("QUEM_AVALIOU", BancaErrorCodes.QuemAvaliouComOutraBanca)]
    [InlineData("SOMENTE_OUTRO_AVALIADOR", null)]
    [InlineData("SEM_PREFERENCIA", null)]
    public void Conferir_AvaliadorasComOutraBanca_ConfereCriterio(string criterio, string? erro)
    {
        ModeloDeFase fase = FaseComRecurso("FASE", [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa)], false,
            JulgadaPelaOutra("primeira", criterio), JulgadaPelaOutra("segunda", criterio));
        ConferenciaDasDeclaracoesDoRecurso.Conferir(Fases(fase), Etapas()).Select(static causa => causa.Error.Code)
            .Should().Equal(erro is null ? [] : [erro, erro]);
    }

    private static BancaRequerida JulgadaPelaOutra(string chave, string criterio)
    {
        BancaRequerida banca = BancaRequerida.Criar(ChaveLocal.Criar(chave).Value,
            Avaliadora(TipoDeBanca.Entrevista, false, TipoMotivoDeDecisao.NotaDaEtapa), [], Individual());
        banca.DeclararDistribuicaoDosCadastros(null, "MANUAL", chave, criterio);
        banca.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso.OutraBancaDaAnalise);
        return banca;
    }

    [Fact]
    public void Conferir_DuasContradicoes_RetornaAmbasNaOrdem()
    {
        BancaRequerida banca = Banca(true);
        banca.DeclararDistribuicaoDosCadastros(null, "MANUAL", "banca", "QUEM_AVALIOU");
        banca.DeclararImpedimentoDeQuemAvaliou(true);
        banca.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso.OutraBancaDaAnalise);
        Conferir(banca).Select(static causa => causa.Error.Code).Should().Equal(
            BancaErrorCodes.QuemAvaliouComImpedimento, BancaErrorCodes.QuemAvaliouComOutraBanca, BancaErrorCodes.BancaQueJulgaORecursoNaoSeAplica);
    }

    [Fact]
    public void Conferir_DeclaracoesIndependentesEmBancaComVotacao_AcumulaRecusasNaOrdem()
    {
        BancaRequerida banca = BancaRequerida.Criar(ChaveLocal.Criar("banca").Value,
            TiposDeBancaCopiadosDeTeste.DeRecursos(), [], BancasDeTeste.Regra());
        banca.DeclararDistribuicaoDosCadastros(null, null, "banca", "QUEM_AVALIOU");
        banca.DeclararImpedimentoDeQuemAvaliou(true);
        banca.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso.OutraBancaDaAnalise);
        banca.DeclararRedesignacao(null, true);
        Conferir(banca).Select(static causa => causa.Error.Code).Should().Equal(
            BancaErrorCodes.QuemAvaliouComImpedimento, BancaErrorCodes.QuemAvaliouComOutraBanca,
            BancaErrorCodes.CriterioDeAtribuicaoDoRecursoNaoSeAplica, BancaErrorCodes.RedesignacaoDeRecursoNaoSeAplica,
            BancaErrorCodes.BancaQueJulgaORecursoNaoSeAplica);
    }

    [Fact]
    public void Conferir_BancaDaEtapa_IndicaALocalizacao()
    {
        BancaDaEtapa banca = BancaDaEtapa.Criar(ChaveLocal.Criar("banca").Value,
            TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista), BancasDeTeste.Regra());
        banca.DeclararDistribuicaoDosCadastros(null, null, "banca", "SOMENTE_OUTRO_AVALIADOR");
        ModeloDeEtapa etapa = EtapaNaFase("FASE") with { Bancas = [banca] };
        ConferenciaDasDeclaracoesDoRecurso.Conferir(Fases(new ModeloDeFase("FASE", 1)), Etapas(etapa))
            .Select(static causa => (causa.Field, causa.Error.Code)).Should()
            .Equal(("etapas[0].bancas[0]", BancaErrorCodes.CriterioDeAtribuicaoDoRecursoNaoSeAplica));
    }

    [Fact]
    public void Conferir_DecisaoPorVotacao_RecusaQuemAvaliou()
    {
        BancaRequerida julgadora = Banca(true);
        julgadora.DeclararDistribuicaoDosCadastros(null, "MANUAL", "banca", "QUEM_AVALIOU");
        BancaRequerida avaliadora = NaFase(Avaliadora(TipoDeBanca.Entrevista, false, TipoMotivoDeDecisao.NotaDaEtapa));
        ModeloDeFase fase = FaseComRecurso("FASE", [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa)], false, avaliadora, julgadora);
        ConferenciaDasDeclaracoesDoRecurso.Conferir(Fases(fase), Etapas()).Select(static causa => causa.Error.Code)
            .Should().Contain(BancaErrorCodes.QuemAvaliouSemDecisaoDeUmaPessoa);
    }

    [Fact]
    public void Conferir_DecisaoIndividual_AceitaQuemAvaliou()
    {
        BancaRequerida julgadora = Banca(true);
        julgadora.DeclararDistribuicaoDosCadastros(null, "MANUAL", "banca", "QUEM_AVALIOU");
        BancaRequerida avaliadora = BancaRequerida.Criar(ChaveLocal.Criar("avaliadora").Value,
            Avaliadora(TipoDeBanca.Entrevista, false, TipoMotivoDeDecisao.NotaDaEtapa), [], Individual());
        ModeloDeFase fase = FaseComRecurso("FASE", [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa)], false, avaliadora, julgadora);
        ConferenciaDasDeclaracoesDoRecurso.Conferir(Fases(fase), Etapas()).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_RecursoNaFaseComFaixaDeIntegrantes_AceitaQuemAvaliou()
    {
        RegraDeDeliberacao regra = RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
            ModoDeDeliberacao.AtoIndividual.Codigo(), null, 0, new(null, null, null, null, null), new(1, 100))).Value!;
        BancaRequerida banca = BancaRequerida.Criar(ChaveLocal.Criar("banca").Value,
            Avaliadora(TipoDeBanca.Entrevista, false, TipoMotivoDeDecisao.NotaDaEtapa), [], regra);
        banca.DeclararDistribuicaoDosCadastros(null, "MANUAL", "banca", "QUEM_AVALIOU").IsSuccess.Should().BeTrue();
        banca.DeclararImpedimentoDeQuemAvaliou(false);
        ModeloDeFase fase = FaseComRecurso("FASE", [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa)], false, banca);
        ConferenciaDasDeclaracoesDoRecurso.Conferir(Fases(fase), Etapas()).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_BancasDeRecursoComEsemVotacao_AceitaAsDuas()
    {
        BancaRequerida individual = Banca(true);
        BancaRequerida colegiada = BancaRequerida.Criar(ChaveLocal.Criar("colegiada").Value,
            TiposDeBancaCopiadosDeTeste.DeRecursos(), [], BancasDeTeste.Regra());
        ModeloDeFase fase = FaseComRecurso("FASE", [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa)], false,
            AvaliadoraDaFase("avaliadora"), individual, colegiada);
        ConferenciaDasDeclaracoesDoRecurso.Conferir(Fases(fase), Etapas()).Should().BeEmpty();
        ConferenciaDasBancas.ConferirRegrasDeDeliberacao(Fases(fase), Etapas()).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_BancaQueNaoAvalia_RecusaDeclaracaoDeQuemJulga()
    {
        BancaRequerida banca = Banca(true);
        banca.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso.PropriaBanca);
        Conferir(banca).Select(static causa => causa.Error.Code).Should().Contain(BancaErrorCodes.BancaQueJulgaORecursoNaoSeAplica);
    }

    [Fact]
    public void Conferir_BancaDedicadaAoRecurso_RecusaDeclaracaoDaAvaliadora()
    {
        BancaRequerida avaliadora = AvaliadoraDaFase("avaliadora");
        avaliadora.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso.PropriaBanca);
        ModeloDeFase fase = FaseComRecurso("FASE", [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa)], false, avaliadora, Banca(true));
        ConferenciaDasDeclaracoesDoRecurso.Conferir(Fases(fase), Etapas()).Select(static causa => causa.Error.Code)
            .Should().Contain(BancaErrorCodes.BancaQueJulgaORecursoNaoSeAplica);
    }

    [Fact]
    public void Conferir_AvaliadorasComDeclaracoesDiferentes_RecusaCadaUma()
    {
        BancaRequerida primeira = AvaliadoraDaFase("primeira");
        BancaRequerida segunda = AvaliadoraDaFase("segunda");
        primeira.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso.PropriaBanca);
        ModeloDeFase fase = FaseComRecurso("FASE", [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa)], false, primeira, segunda);
        ConferenciaDasDeclaracoesDoRecurso.Conferir(Fases(fase), Etapas()).Where(static causa => causa.Error.Code == BancaErrorCodes.BancaQueJulgaORecursoDivergente)
            .Select(static causa => causa.Field).Should().Equal("fases[0].bancasRequeridas[0]", "fases[0].bancasRequeridas[1]");
    }

    [Fact]
    public void Conferir_JulgadorasComCriteriosDiferentes_RecusaCadaUma()
    {
        BancaRequerida primeira = AvaliadoraDaFase("primeira");
        BancaRequerida segunda = AvaliadoraDaFase("segunda");
        primeira.DeclararDistribuicaoDosCadastros(null, null, "banca", "SEM_PREFERENCIA");
        ModeloDeFase fase = FaseComRecurso("FASE", [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa)], false, primeira, segunda);
        ConferenciaDasDeclaracoesDoRecurso.Conferir(Fases(fase), Etapas()).Count(static causa => causa.Error.Code == BancaErrorCodes.CriteriosDeAtribuicaoDoRecursoDiferentes)
            .Should().Be(2);
    }

    [Theory]
    [InlineData(BancaQueJulgaORecurso.PropriaBanca)]
    [InlineData(BancaQueJulgaORecurso.OutraBancaDaAnalise)]
    public void Conferir_DuasAvaliadorasComMesmaDeclaracao_Aceita(BancaQueJulgaORecurso julgamento)
    {
        BancaRequerida primeira = AvaliadoraDaFase("primeira");
        BancaRequerida segunda = AvaliadoraDaFase("segunda");
        primeira.DeclararBancaQueJulgaORecurso(julgamento);
        segunda.DeclararBancaQueJulgaORecurso(julgamento);
        primeira.DeclararImpedimentoDeQuemAvaliou(true);
        segunda.DeclararImpedimentoDeQuemAvaliou(true);
        ModeloDeFase fase = FaseComRecurso("FASE", [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa)], false, primeira, segunda);
        ConferenciaDasDeclaracoesDoRecurso.Conferir(Fases(fase), Etapas()).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_SemDeclaracoesDeRecurso_NaoRecusa()
    {
        ModeloDeFase fase = FaseComRecurso("FASE", [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa)], false,
            AvaliadoraDaFase("primeira"), AvaliadoraDaFase("segunda"));
        ConferenciaDasDeclaracoesDoRecurso.Conferir(Fases(fase), Etapas()).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_BancaDedicadaSemDeclaracaoDeQuemJulga_Aceita()
    {
        ModeloDeFase fase = FaseComRecurso("FASE", [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa)], false,
            AvaliadoraDaFase("primeira"), AvaliadoraDaFase("segunda"), Banca(true));
        ConferenciaDasDeclaracoesDoRecurso.Conferir(Fases(fase), Etapas()).Should().BeEmpty();
    }

    private static BancaRequerida AvaliadoraDaFase(string chave) => BancaRequerida.Criar(ChaveLocal.Criar(chave).Value,
        Avaliadora(TipoDeBanca.Entrevista, false, TipoMotivoDeDecisao.NotaDaEtapa), [], BancasDeTeste.Regra());

    [Theory]
    [InlineData("PCD", false)]
    [InlineData("AC", true)]
    public void Conferir_CompetenciasDasAvaliadoras_ConsideraModalidades(string modalidade, bool mesmaCompetencia)
    {
        (BancaRequerida primeira, BancaRequerida segunda) = AvaliadorasComDeclaracoesDiferentes();
        ModeloDeFase fase = FaseComRecurso("FASE", [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa)], false, primeira, segunda);
        ConferenciasDasBancasPorChave filtros = new([ApoioDasCompetenciasDasBancas.Filtro(primeira.Chave, "AC"), ApoioDasCompetenciasDasBancas.Filtro(segunda.Chave, modalidade)]);
        IEnumerable<string> codigos = ConferenciaDasDeclaracoesDoRecurso.Conferir(Fases(fase), Etapas(), filtros).Select(static causa => causa.Error.Code);
        codigos.Should().Equal(mesmaCompetencia ? [BancaErrorCodes.QuemAvaliouSemDecisaoDeUmaPessoa,
            BancaErrorCodes.BancaQueJulgaORecursoDivergente, BancaErrorCodes.BancaQueJulgaORecursoDivergente,
            BancaErrorCodes.CriteriosDeAtribuicaoDoRecursoDiferentes, BancaErrorCodes.CriteriosDeAtribuicaoDoRecursoDiferentes] : []);
    }

    private static (BancaRequerida Primeira, BancaRequerida Segunda) AvaliadorasComDeclaracoesDiferentes()
    {
        BancaRequerida primeira = BancaRequerida.Criar(ChaveLocal.Criar("primeira").Value,
            Avaliadora(TipoDeBanca.Entrevista, false, TipoMotivoDeDecisao.NotaDaEtapa), [], Individual());
        BancaRequerida segunda = AvaliadoraDaFase("segunda");
        primeira.DeclararDistribuicaoDosCadastros(null, "MANUAL", "primeira", "QUEM_AVALIOU");
        segunda.DeclararDistribuicaoDosCadastros(null, null, "segunda", "SEM_PREFERENCIA");
        primeira.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso.PropriaBanca);
        segunda.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso.OutraBancaDaAnalise);
        return (primeira, segunda);
    }

    [Fact]
    public void Conferir_ItemIndeterminado_NaoAfirmaQueAvaliadoraNaoJulga()
    {
        BancaRequerida banca = AvaliadoraDaFase("avaliadora");
        banca.DeclararDistribuicaoDosCadastros(null, null, "banca", "QUEM_AVALIOU");
        banca.DeclararRedesignacao(false, true);
        banca.DeclararImpedimentoDeQuemAvaliou(true);
        ModeloDeFase fase = FaseComRecurso("FASE", [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa)], false, banca);
        ApoioDaSegundaInstancia.Cenario cenario = ApoioDaSegundaInstancia.Montar([fase], [], "etapas");
        ConferenciaDasDeclaracoesDoRecurso.Conferir(cenario.Cronograma, cenario.Etapas).Select(static causa => causa.Error.Code)
            .Should().Contain(BancaErrorCodes.QuemAvaliouComImpedimento)
            .And.NotContain(BancaErrorCodes.CriterioDeAtribuicaoDoRecursoNaoSeAplica)
            .And.NotContain(BancaErrorCodes.RedesignacaoDeRecursoNaoSeAplica);
    }
}
