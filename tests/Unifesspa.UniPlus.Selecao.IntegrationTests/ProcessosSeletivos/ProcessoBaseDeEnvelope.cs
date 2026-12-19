namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O processo mínimo que as provas de fidelidade do envelope compartilham: atendimento especializado
/// com um recurso, uma distribuição de vagas, a classificação importada, uma fase única com uma etapa, o
/// formulário, a cobrança de taxa declarada e as declarações obrigatórias.
/// </summary>
internal static class ProcessoBaseDeEnvelope
{
    public static ProcessoSeletivo Montar(string titulo, FaseCronograma fase)
    {
        ProcessoSeletivo processo = ProcessoSemConfiguracao(titulo);
        processo.DefinirAtendimentoEspecializado(
            RecursoDeAtendimentoDeTeste.Criar()).IsSuccess.Should().BeTrue();
        DefinirDistribuicaoDaModalidadeAmpla(processo);
        PreenchimentoFederalDeTeste.DeclararConformeDistribuicao(processo);
        DefinirClassificacaoImportada(processo);
        processo.DefinirCronogramaFases([fase], [], new([])).IsSuccess.Should().BeTrue();
        DefinirEtapaDeProvaObjetiva(processo, fase.Codigo);
        DefinirTaxaEDeclaracoesObrigatorias(processo);
        Cenarios.PublicoDasEtapasDeTeste.Declarar(processo, processo.Etapas[0]);
        Cenarios.PublicoDasEtapasDeTeste.DeclararBancas(processo);
        return processo;
    }

    private static ProcessoSeletivo ProcessoSemConfiguracao(string titulo) =>
        ProcessoSeletivo.Criar(
            titulo, TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!,
            identificadorLegivel: IdentificadoresDeTeste.Novo());

    private static void DefinirDistribuicaoDaModalidadeAmpla(ProcessoSeletivo processo)
    {
        ConfiguracaoDistribuicaoVagas distribuicao = ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
            new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = 40, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = ExemploDeProcessoSeletivo.Regra(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), 'a'), Modalidades = [ModalidadeAmpla()] },
            new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;
        processo.DefinirDistribuicaoVagas([distribuicao], DadosDeModalidadeDeTeste.DoCatalogo)
            .IsSuccess.Should().BeTrue();
    }

    private static ModalidadeSelecionada ModalidadeAmpla() =>
        ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with { RegraRemanejamento = null, BaseLegal = "Res. Unifesspa 532/2021" }, 40).Value!;

    private static void DefinirClassificacaoImportada(ProcessoSeletivo processo) =>
        processo.DefinirClassificacao(
            ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
            {
                RegraCalculo = ExemploDeProcessoSeletivo.Regra(RegraDeCalculoDaNota.ClassificacaoImportada.Codigo(), 'b'),
                RegraOrdemAlocacao = ExemploDeProcessoSeletivo.Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), 'c'),
            }).Value!).IsSuccess.Should().BeTrue();

    /// <summary>A fase única do processo mínimo: sem bancas e sem recurso, com um produto definitivo.</summary>
    public static FaseCronograma FaseUnica(string codigo, string produtoCodigo, bool permitePedidoDeReenvio) =>
        FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(
                origemId: Guid.CreateVersion7(), codigo: codigo, origemData: OrigemDataFase.NoEdital, agrupaEtapas: true, permitePedidoDeReenvio: permitePedidoDeReenvio, coletaInscricao: true,
                coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(
                Ordem: 1, Inicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologa(resultado: produtoCodigo),
            bancasRequeridas: [BancasDeTeste.DaHomologacaoDasInscricoesDaFase()]).Value!;

    private static void DefinirEtapaDeProvaObjetiva(ProcessoSeletivo processo, string faseCodigo) =>
        processo.DefinirEtapas([
            EtapaProcesso.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("etapa").Value!,
                new IdentificacaoDaEtapa(Nome: "Prova Objetiva", Carater: CaraterEtapa.Classificatoria, TipoEtapa: TipoEtapaSnapshot.Criar(new Guid("019fee1e-7000-7000-8000-000000000001"), "PROVA_OBJETIVA", "Prova Objetiva", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!, Ordem: 1, FaseCodigo: faseCodigo),
                new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: 10m, PassoDoLancamento: null, FormaDeAvaliacao: FormaDeAvaliacao.Objetiva, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!,
        ], new([])).IsSuccess.Should().BeTrue();

    private static void DefinirTaxaEDeclaracoesObrigatorias(ProcessoSeletivo processo)
    {
        FormularioDeTeste.GarantirFormularioDeInscricaoPropria(processo);
        processo.DefinirTaxaInscricao(
            ConfiguracaoTaxaInscricao.Criar(cobra: false, valor: null, fundamentosCodigos: null).Value!).IsSuccess.Should().BeTrue();
        DeclaracoesObrigatoriasDeTeste.Declarar(processo);
    }
}
