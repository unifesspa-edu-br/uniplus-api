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
    private static BancaRequerida Banca(bool julga) => BancaRequerida.Criar(ChaveLocal.Criar("banca").Value,
        julga ? TiposDeBancaCopiadosDeTeste.DeRecursos() : TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista), [], BancasDeTeste.Regra());

    private static IReadOnlyList<FieldError> Conferir(BancaRequerida banca) => ConferenciaDasDeclaracoesDoRecurso.Conferir(
        Fases(new ModeloDeFase("FASE", 1) { Bancas = [banca] }), Etapas());

    [Theory]
    [InlineData("QUEM_AVALIOU", true, BancaErrorCodes.QuemAvaliouComImpedimento)]
    [InlineData("QUEM_AVALIOU", false, null)]
    [InlineData("SOMENTE_OUTRO_AVALIADOR", true, null)]
    [InlineData("SEM_PREFERENCIA", true, null)]
    public void Conferir_Impedimento_ConfereCriterio(string criterio, bool impede, string? erro)
    {
        BancaRequerida banca = Banca(true);
        banca.DeclararDistribuicaoDosCadastros(null, null, "banca", criterio);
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
        banca.DeclararDistribuicaoDosCadastros(null, null, "banca", criterio);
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

    [Fact]
    public void Conferir_DuasContradicoes_RetornaAmbasNaOrdem()
    {
        BancaRequerida banca = Banca(true);
        banca.DeclararDistribuicaoDosCadastros(null, null, "banca", "QUEM_AVALIOU");
        banca.DeclararImpedimentoDeQuemAvaliou(true);
        banca.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso.OutraBancaDaAnalise);
        Conferir(banca).Select(static causa => causa.Error.Code).Should().Equal(
            BancaErrorCodes.QuemAvaliouComImpedimento, BancaErrorCodes.QuemAvaliouComOutraBanca, BancaErrorCodes.BancaQueJulgaORecursoNaoSeAplica);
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
        julgadora.DeclararDistribuicaoDosCadastros(null, null, "banca", "QUEM_AVALIOU");
        BancaRequerida avaliadora = NaFase(Avaliadora(TipoDeBanca.Entrevista, false, TipoMotivoDeDecisao.NotaDaEtapa));
        ModeloDeFase fase = FaseComRecurso("FASE", [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa)], false, avaliadora, julgadora);
        ConferenciaDasDeclaracoesDoRecurso.Conferir(Fases(fase), Etapas()).Select(static causa => causa.Error.Code)
            .Should().Contain(BancaErrorCodes.QuemAvaliouSemDecisaoDeUmaPessoa);
    }

    [Fact]
    public void Conferir_DecisaoIndividual_AceitaQuemAvaliou()
    {
        BancaRequerida julgadora = Banca(true);
        julgadora.DeclararDistribuicaoDosCadastros(null, null, "banca", "QUEM_AVALIOU");
        RegraDeDeliberacao individual = RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
            ModoDeDeliberacao.AtoIndividual.Codigo(), 1, 0, new(null, null, null, null, null))).Value!;
        BancaRequerida avaliadora = BancaRequerida.Criar(ChaveLocal.Criar("avaliadora").Value,
            Avaliadora(TipoDeBanca.Entrevista, false, TipoMotivoDeDecisao.NotaDaEtapa), [], individual);
        ModeloDeFase fase = FaseComRecurso("FASE", [Procedimento(TipoMotivoDeDecisao.NotaDaEtapa)], false, avaliadora, julgadora);
        ConferenciaDasDeclaracoesDoRecurso.Conferir(Fases(fase), Etapas()).Should().BeEmpty();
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
        RegraDeDeliberacao individual = RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
            ModoDeDeliberacao.AtoIndividual.Codigo(), 1, 0, new(null, null, null, null, null))).Value!;
        BancaRequerida primeira = BancaRequerida.Criar(ChaveLocal.Criar("primeira").Value,
            Avaliadora(TipoDeBanca.Entrevista, false, TipoMotivoDeDecisao.NotaDaEtapa), [], individual);
        BancaRequerida segunda = AvaliadoraDaFase("segunda");
        primeira.DeclararDistribuicaoDosCadastros(null, null, "primeira", "QUEM_AVALIOU");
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
