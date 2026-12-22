namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.RecursosParaQuemJulga;

/// <summary>
/// A habilitação com o recurso aberto na fase: na análise documental uma só pessoa avalia e uma só pessoa decide o recurso; a
/// heteroidentificação e a avaliação biopsicossocial são decididas por votação e o recurso delas também.
/// </summary>
public sealed class RecursoDecididoPorUmaPessoaTests
{
    private const string Habilitacao = "HABILITACAO";
    private const string BancaDaAnalise = "etapas[0].bancas[1]";
    private const string VotacaoExigida = BancaErrorCodes.RegraDeDeliberacaoObrigatoria;

    private static RegraDeDeliberacao UmaPessoa() => RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
        ModoDeDeliberacao.AtoIndividual.Codigo(), null, 0, new(null, null, null, null, null), new FaixaDeIntegrantes(1, 100))).Value!;

    private static BancaDaEtapa Banca(TipoDeBancaCopiado tipo, RegraDeDeliberacao? regra, string? forma = null, string? criterio = null, bool? impede = null)
    {
        BancaDaEtapa banca = BancaDaEtapa.Criar(ChaveLocal.Criar("banca").Value, tipo, regra);
        banca.DeclararDistribuicaoDosCadastros(null, forma, criterio, "banca").IsSuccess.Should().BeTrue();
        banca.DeclararImpedimentoDeQuemAvaliou(impede);
        return banca;
    }

    private static BancaDaEtapa DeRecursos(string? forma = "MANUAL", string? criterio = "PREFERIR_QUEM_AVALIOU", bool? impede = false) =>
        Banca(TiposDeBancaCopiadosDeTeste.DeRecursos(), UmaPessoa(), forma, criterio, impede);

    private static ModeloDeEtapa Etapa(string nome, TipoDeBanca tipo, TipoMotivoDeDecisao decide, RegraDeDeliberacao? regraDeQuemAvalia, params BancaDaEtapa[] deRecursos) =>
        EtapaNaFase(Habilitacao, nome) with { TiposDeDecisao = [decide.Codigo()], Bancas = [Banca(Avaliadora(tipo, false, decide), regraDeQuemAvalia), .. deRecursos] };

    private static ModeloDeEtapa Documental(RegraDeDeliberacao? regraDeQuemAvalia, params BancaDaEtapa[] deRecursos) =>
        Etapa("Análise documental", TipoDeBanca.AnaliseDocumental, TipoMotivoDeDecisao.AnaliseDocumental, regraDeQuemAvalia, deRecursos);

    private static CronogramaDoProcesso Cronograma(params BancaRequerida[] bancasDaFase) => Fases(FaseComRecurso(
        Habilitacao,
        [Procedimento(TipoMotivoDeDecisao.AnaliseDocumental), Procedimento(TipoMotivoDeDecisao.Heteroidentificacao), Procedimento(TipoMotivoDeDecisao.AvaliacaoBiopsicossocial)],
        false,
        bancasDaFase));

    private static (string? Campo, string Codigo)[] Recusas(CronogramaDoProcesso cronograma, params ModeloDeEtapa[] etapas)
    {
        EtapasDoProcesso declaradas = Etapas(etapas);
        return [.. ConferenciaDasBancas.ConferirRegrasDeDeliberacao(cronograma, declaradas)
            .Concat(ConferenciaDaDistribuicaoDosRecursos.Conferir(cronograma, declaradas))
            .Select(static recusa => (recusa.Field, recusa.Error.Code))];
    }

    private static (string? Campo, string Codigo)[] RecusasDaAnalise(params BancaDaEtapa[] deRecursos) =>
        Recusas(Cronograma(), Documental(UmaPessoa(), deRecursos));

    [Fact(DisplayName = "As bancas do PSR e da Medicina são aceitas: uma pessoa decide o recurso dos documentos e as outras duas decisões seguem com votação")]
    public void BancasDoPsrEDaMedicina_SaoAceitas() =>
        Recusas(
            Cronograma(BancasDeTeste.DeRecursosDaFase()),
            Documental(UmaPessoa(), DeRecursos()),
            Etapa("Heteroidentificação", TipoDeBanca.Heteroidentificacao, TipoMotivoDeDecisao.Heteroidentificacao, BancasDeTeste.Regra(), BancasDeTeste.DeRecursosDaEtapa()),
            Etapa("Avaliação biopsicossocial", TipoDeBanca.AvaliacaoBiopsicossocial, TipoMotivoDeDecisao.AvaliacaoBiopsicossocial, BancasDeTeste.Regra()))
        .Should().BeEmpty();

    [Fact(DisplayName = "A banca em que uma só pessoa decide pede ao menos um integrante, e a faixa de 1 a 100 atende")]
    public void MinimoDeIntegrantes_ContinuaOMesmo() =>
        ConferenciaDasBancas.ConferirMinimoDeIntegrantes(Cronograma(), Etapas(Documental(UmaPessoa(), DeRecursos())), CorretoresDeTeste.SemConsolidacao)
            .Should().BeEmpty();

    [Theory(DisplayName = "O painel mostra conforme a banca coerente e aponta a que não informa como os recursos chegam")]
    [InlineData("MANUAL", true)]
    [InlineData(null, false)]
    public void Painel_MostraADistribuicaoDosRecursos(string? forma, bool conforme) =>
        ConferenciaDasBancas.Itens(OrigemCandidatos.InscricaoPropria, Cronograma(), Etapas(Documental(UmaPessoa(), DeRecursos(forma))), CorretoresDeTeste.SemConsolidacao)
            .Single(static item => item.Codigo == "cronograma_banca_de_recursos_com_distribuicao_coerente").Ok.Should().Be(conforme);

    [Theory(DisplayName = "O recurso contra decisão tomada por votação não é decidido por uma só pessoa")]
    [InlineData(TipoDeBanca.Heteroidentificacao, TipoMotivoDeDecisao.Heteroidentificacao)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial, TipoMotivoDeDecisao.AvaliacaoBiopsicossocial)]
    [InlineData(TipoDeBanca.AnaliseDocumental, TipoMotivoDeDecisao.AnaliseDocumental)]
    public void OrigemComVotacao_ExigeVotacao(TipoDeBanca tipo, TipoMotivoDeDecisao decide) =>
        Recusas(Cronograma(), Etapa("Etapa", tipo, decide, BancasDeTeste.Regra(), DeRecursos()))
            .Should().Equal((BancaDaAnalise, VotacaoExigida));

    [Fact(DisplayName = "A banca da fase que julga também uma decisão tomada por votação precisa declarar a votação")]
    public void BancaDaFaseComOrigensDiferentes_ExigeVotacao()
    {
        BancaRequerida daFase = BancaRequerida.Criar(ChaveLocal.Criar("recursos").Value, TiposDeBancaCopiadosDeTeste.DeRecursos(), [], UmaPessoa());

        Recusas(
            Cronograma(daFase),
            Documental(UmaPessoa()),
            Etapa("Avaliação biopsicossocial", TipoDeBanca.AvaliacaoBiopsicossocial, TipoMotivoDeDecisao.AvaliacaoBiopsicossocial, BancasDeTeste.Regra()))
            .Should().Equal(("fases[0].bancasRequeridas[0]", VotacaoExigida));
    }

    [Fact(DisplayName = "A banca da fase que só julga decisões de uma pessoa é aceita sem votação, com a forma de atribuição")]
    public void BancaDaFaseSoComOrigemIndividual_ExigeSoAForma()
    {
        BancaRequerida daFase = BancaRequerida.Criar(ChaveLocal.Criar("recursos").Value, TiposDeBancaCopiadosDeTeste.DeRecursos(), [], UmaPessoa());
        CronogramaDoProcesso cronograma = Fases(FaseComRecurso(Habilitacao, [Procedimento(TipoMotivoDeDecisao.AnaliseDocumental)], false, daFase));

        Recusas(cronograma, Documental(UmaPessoa())).Should().Equal(("fases[0].bancasRequeridas[0].formaDeAtribuicaoAosAvaliadores", BancaErrorCodes.FormaDeAtribuicaoObrigatoria));
    }

    [Fact(DisplayName = "A banca que julga por não haver banca dedicada continua exigindo votação")]
    public void AvaliadoraSemDedicada_ExigeVotacao() =>
        RecusasDaAnalise().Should().Equal(("etapas[0].bancas[0]", VotacaoExigida));

    [Fact(DisplayName = "A banca de 2ª instância em que uma só pessoa decide é recusada")]
    public void SegundaInstancia_ExigeVotacao() =>
        RecusasDaAnalise(DeRecursos(), Banca(TiposDeBancaCopiadosDeTeste.DeSegundaInstancia(), UmaPessoa()))
            .Should().Equal(("etapas[0].bancas[2]", VotacaoExigida));

    [Fact(DisplayName = "Quem avaliou sem declarar como delibera é recusado por isso, e a votação do recurso não é cobrada às cegas")]
    public void AvaliadoraSemRegra_NaoCobraAVotacaoDoRecurso()
    {
        CronogramaDoProcesso cronograma = Cronograma();
        FieldError recusa = ConferenciaDasBancas.ConferirRegrasDeDeliberacao(cronograma, Etapas(Documental(null, DeRecursos()))).Should().ContainSingle().Subject;

        recusa.Field.Should().Be("etapas[0].bancas[0]");
        recusa.Error.Message.Should().Contain("não declara a regra de deliberação");
    }

    [Theory(DisplayName = "Cada critério é aceito na banca em que uma só pessoa decide, e a ausência também")]
    [InlineData("PREFERIR_QUEM_AVALIOU", null)]
    [InlineData("SOMENTE_OUTRO_AVALIADOR", false)]
    [InlineData("SOMENTE_OUTRO_AVALIADOR", true)]
    [InlineData("SEM_PREFERENCIA", true)]
    [InlineData(null, true)]
    public void CriterioCompativel_EAceito(string? criterio, bool? impede) =>
        RecusasDaAnalise(DeRecursos("MANUAL", criterio, impede)).Should().BeEmpty();

    [Fact(DisplayName = "Sem votação e sem forma de atribuição, a banca de recurso é recusada")]
    public void SemForma_Recusa() =>
        RecusasDaAnalise(DeRecursos(forma: null)).Should().Equal((BancaDaAnalise + ".formaDeAtribuicaoAosAvaliadores", BancaErrorCodes.FormaDeAtribuicaoObrigatoria));

    [Fact(DisplayName = "Preferir quem avaliou e impedi-lo de julgar é recusado")]
    public void PreferirComImpedimento_Recusa() =>
        RecusasDaAnalise(DeRecursos(impede: true)).Should().Equal((BancaDaAnalise + ".criterioDeAtribuicaoDoRecurso", BancaErrorCodes.CriterioDeAtribuicaoIncompativelComImpedimento));

    [Fact(DisplayName = "O critério é recusado na banca que avalia e na banca de recurso que decide por votação")]
    public void CriterioForaDoLugar_Recusa()
    {
        BancaDaEtapa avaliadora = Banca(Avaliadora(TipoDeBanca.AnaliseDocumental, false, TipoMotivoDeDecisao.AnaliseDocumental), UmaPessoa(), "MANUAL", "SEM_PREFERENCIA");
        BancaDaEtapa comVotacao = Banca(TiposDeBancaCopiadosDeTeste.DeRecursos(), BancasDeTeste.Regra(), "MANUAL", "SEM_PREFERENCIA");

        Recusas(Cronograma(), EtapaNaFase(Habilitacao, "Análise documental") with { Bancas = [avaliadora, comVotacao] }).Should().Equal(
            ("etapas[0].bancas[0].criterioDeAtribuicaoDoRecurso", BancaErrorCodes.CriterioDeAtribuicaoDoRecursoNaoSeAplica),
            (BancaDaAnalise + ".criterioDeAtribuicaoDoRecurso", BancaErrorCodes.CriterioDeAtribuicaoDoRecursoNaoSeAplica));
    }

    [Fact(DisplayName = "As recusas que não dependem umas das outras saem juntas, na ordem das conferências")]
    public void RecusasIndependentes_SaemJuntas()
    {
        BancaDaEtapa segundaInstancia = Banca(TiposDeBancaCopiadosDeTeste.DeSegundaInstancia(), UmaPessoa(), "MANUAL", "SEM_PREFERENCIA");

        RecusasDaAnalise(DeRecursos(forma: null, impede: true), segundaInstancia).Should().Equal(
            ("etapas[0].bancas[2]", VotacaoExigida),
            (BancaDaAnalise + ".formaDeAtribuicaoAosAvaliadores", BancaErrorCodes.FormaDeAtribuicaoObrigatoria),
            ("etapas[0].bancas[2].criterioDeAtribuicaoDoRecurso", BancaErrorCodes.CriterioDeAtribuicaoDoRecursoNaoSeAplica),
            (BancaDaAnalise + ".criterioDeAtribuicaoDoRecurso", BancaErrorCodes.CriterioDeAtribuicaoIncompativelComImpedimento));
    }

    private static readonly string[] CodigosDestaConferencia =
    [
        VotacaoExigida,
        BancaErrorCodes.FormaDeAtribuicaoObrigatoria,
        BancaErrorCodes.CriterioDeAtribuicaoDoRecursoNaoSeAplica,
        BancaErrorCodes.CriterioDeAtribuicaoIncompativelComImpedimento,
        BancaErrorCodes.VotacaoDoRecursoAindaNaoAceita,
    ];

    // A publicação e a retificação usam esta mesma conferência da configuração inteira; o painel lê o mesmo contexto.
    private static ((string? Campo, string Codigo)[] Recusas, bool PainelConforme) NaConfiguracaoInteira(params ModeloDeEtapa[] etapas)
    {
        ModeloDeFase fase = FaseComRecurso(
            Habilitacao, [Procedimento(TipoMotivoDeDecisao.AnaliseDocumental), Procedimento(TipoMotivoDeDecisao.Heteroidentificacao)], false);
        ConfiguracaoDeclarada configuracao = ApoioDoMinimoDeBancas.ConfiguracaoComCompetenciasConhecidas([fase.Adotada()], [.. etapas.Select(static etapa => etapa.Adotada())], ProcessoConformeFactory.Criar().Declaracao());
        ContextoDaConferencia contexto = ContextoDaConferencia.De(configuracao, CadastrosDeTeste.Padrao);
        string[] itens = ["cronograma_banca_com_regra_de_deliberacao", "cronograma_banca_de_recursos_com_distribuicao_coerente"];
        bool conforme = ConferenciaDasBancas.Itens(OrigemCandidatos.InscricaoPropria, contexto.Cronograma, contexto.Etapas, CadastrosDeTeste.Padrao.Corretores)
            .Where(item => itens.Contains(item.Codigo)).All(static item => item.Ok);

        return ([.. CausasQueImpedemCongelar.De(configuracao, CadastrosDeTeste.Padrao)
            .Where(static causa => CodigosDestaConferencia.Contains(causa.Error.Code))
            .Select(static causa => (causa.Field, causa.Error.Code))], conforme);
    }

    [Fact(DisplayName = "Na conferência da configuração inteira, a banca coerente não recebe recusa e o painel fica conforme")]
    public void ConfiguracaoInteira_BancaCoerente_SemRecusa()
    {
        ((string? Campo, string Codigo)[] recusas, bool conforme) = NaConfiguracaoInteira(Documental(UmaPessoa(), DeRecursos()));

        recusas.Should().BeEmpty();
        conforme.Should().BeTrue();
    }

    // A etapa adotada guarda as bancas na ordem do código do tipo: a de recursos vem antes da heteroidentificação.
    [Fact(DisplayName = "Na conferência da configuração inteira, a decisão por votação e as declarações contraditórias são recusadas uma vez cada, na ordem, e o painel acusa")]
    public void ConfiguracaoInteira_RecusasSimultaneas_SaemUmaVezNaOrdem()
    {
        ((string? Campo, string Codigo)[] recusas, bool conforme) = NaConfiguracaoInteira(
            Etapa("Heteroidentificação", TipoDeBanca.Heteroidentificacao, TipoMotivoDeDecisao.Heteroidentificacao, BancasDeTeste.Regra(), DeRecursos(criterio: null)),
            Documental(UmaPessoa(), DeRecursos(forma: null, impede: true)));

        recusas.Should().Equal(
            ("etapas[0].bancas[0]", VotacaoExigida),
            ("etapas[1].bancas[1].formaDeAtribuicaoAosAvaliadores", BancaErrorCodes.FormaDeAtribuicaoObrigatoria),
            ("etapas[1].bancas[1].criterioDeAtribuicaoDoRecurso", BancaErrorCodes.CriterioDeAtribuicaoIncompativelComImpedimento));
        conforme.Should().BeFalse();
    }

    private static RegraDeDeliberacao PorUnanimidade() => RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
        ModoDeDeliberacao.ColegiadaComVotacao.Codigo(), 3, Suplentes: 0, new(
            2, CriterioDeVotacao.Unanimidade.Codigo(), Desempate: null, EncerramentoDaVotacao.PresidenciaNoQuorum.Codigo(),
            ResultadoSemUnanimidade.Desfavoravel.Codigo()))).Value!;

    [Fact(DisplayName = "A falta da votação, a falta da forma de atribuição e a votação não aplicada saem nesta ordem")]
    public void ConfiguracaoInteira_DeliberacaoDistribuicaoEVotacaoNaoAplicada_SaemNaOrdem()
    {
        ((string? Campo, string Codigo)[] recusas, _) = NaConfiguracaoInteira(
            Etapa("Heteroidentificação", TipoDeBanca.Heteroidentificacao, TipoMotivoDeDecisao.Heteroidentificacao, BancasDeTeste.Regra(), DeRecursos(criterio: null)),
            Documental(UmaPessoa(), DeRecursos(forma: null)),
            Etapa("Entrevista", TipoDeBanca.Entrevista, TipoMotivoDeDecisao.NotaDaEtapa, BancasDeTeste.Regra(),
                Banca(TiposDeBancaCopiadosDeTeste.DeRecursos(), PorUnanimidade())));

        recusas.Should().Equal(
            ("etapas[0].bancas[0]", VotacaoExigida),
            ("etapas[1].bancas[1].formaDeAtribuicaoAosAvaliadores", BancaErrorCodes.FormaDeAtribuicaoObrigatoria),
            ("etapas[2].bancas[0]", BancaErrorCodes.VotacaoDoRecursoAindaNaoAceita));
    }
}
