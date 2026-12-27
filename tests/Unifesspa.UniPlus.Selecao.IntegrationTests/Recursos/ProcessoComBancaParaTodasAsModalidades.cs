namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Um processo pronto para publicar cuja fase do resultado decide a classificação e tem uma banca que a avalia e uma só banca de
/// recursos. As duas declaram, no filtro, todas as modalidades que o processo oferta.
/// </summary>
internal static class ProcessoComBancaParaTodasAsModalidades
{
    private static readonly string[] AcoesAfirmativas = ["AC_I", "AC_Q"];

    internal static ProcessoSeletivo Novo(string nome)
    {
        ProcessoSeletivo processo = CenarioDeRetificacaoPersistida.NovoProcessoConforme(nome);
        Exigir(processo.DefinirDistribuicaoVagas([Oferta()], DadosDeModalidadeDeTeste.DoCatalogo));
        Exigir(processo.DefinirPreenchimentoDasVagas(PreenchimentoFederalDeTeste.CriarParaOfertas(processo)));
        Exigir(processo.DefinirCronogramaFases([FaseDoResultado(processo.CronogramaFases.Single())], [], new([])));
        PublicoDasEtapasDeTeste.DeclararPublicoEBancas(processo, processo.Etapas.Single(), substituir: true);
        return processo;
    }

    /// <summary>A classificação que a fase do processo decidiu, como o recurso a contesta.</summary>
    internal static DecisaoContestada Classificacao(ProcessoSeletivo processo) => DecisaoContestada.Criar(
        LugarDaDecisao.DaFase(processo.CronogramaFases.Single().TipoFaseOrigemId), TipoMotivoDeDecisao.Classificacao, alvo: null, chamadaId: null);

    private static void Exigir(Result declaracao) => declaracao.IsSuccess.Should().BeTrue(declaracao.Error?.Message);

    private static ConfiguracaoDistribuicaoVagas Oferta() => ConfiguracaoDistribuicaoVagas.Criar(
        Guid.CreateVersion7(),
        new DistribuicaoDeVagasDeclarada
        {
            VagasOfertadasBase = 40,
            PercentualDaReservaLegal = 1m,
            RegraDeDistribuicao = Regra(RegraDeDistribuicaoDeVagas.Institucional.Codigo()),
            Modalidades = [Ampla(), .. AcoesAfirmativas.Select(AcaoAfirmativa)],
        },
        new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).ValorEsperado();

    private static ModalidadeSelecionada Ampla() => ModalidadeSelecionada.Criar(
        ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas), 36).ValorEsperado();

    private static ModalidadeSelecionada AcaoAfirmativa(string codigo) => ModalidadeSelecionada.Criar(
        ModalidadesNoCadastroDeTeste.Da(codigo, NaturezaLegalModalidade.AcaoAfirmativa, ComposicaoVagasModalidade.SuplementarAoTotal) with
        {
            RegraRemanejamento = RegraRemanejamentoModalidade.DestinoUnico,
            RemanejamentoDestino = "AC",
            AcaoQuandoIndeferido = "RETIRA_A_MODALIDADE",
        }, 2).ValorEsperado();

    /// <summary>A mesma fase, que passa a decidir a classificação e a admitir recurso contra ela.</summary>
    private static FaseCronograma FaseDoResultado(FaseCronograma fase) => FaseCronograma.Criar(
        fase.Chave,
        OrigensDoTipoDeFaseDeTeste.Da(
            fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas, fase.PermitePedidoDeReenvio, fase.ColetaInscricao,
            fase.ColetaSolicitacaoIsencao),
        new(fase.Ordem, fase.Inicio, fase.Fim, fase.UnidadeResponsavel),
        PublicacoesDaClassificacao(),
        [BancasDeTeste.DaFase(TipoDeBanca.AvaliadoraDaClassificacao), BancasDeTeste.DeRecursosDaFase()]).ValorEsperado();

    private static PublicacoesDaFase PublicacoesDaClassificacao()
    {
        ProdutoDaFase preliminar = ProdutoDaFase.Criar(HomologacaoDasInscricoesDeTeste.ResultadoDaFase, PapelDaPublicacaoPrevista.Preliminar);
        ProdutoDaFase definitivo = ProdutoDaFase.Criar(HomologacaoDasInscricoesDeTeste.ResultadoDaFase, PapelDaPublicacaoPrevista.Definitivo);
        RegraRecursoFase recurso = RegraRecursoFase.Criar(
            Regra(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo()),
            ParametrosDoRecursoDeTeste.Declarados() with { FormularioCodigo = HomologacaoDasInscricoesDeTeste.FormularioDoRecurso },
            preliminar.Id,
            ProcedimentosDeRecurso.De([ProcedimentoDeRecursoDeclarado.De(
                TipoMotivoDeDecisao.Classificacao, alvo: null, Regra(RegraDeProcedimentoDoRecurso.Recalculo.Codigo()))])).ValorEsperado();
        return new([preliminar, definitivo], recurso, [TipoMotivoDeDecisao.Classificacao.Codigo()]);
    }

    private static ReferenciaRegra Regra(string codigo) => ReferenciaRegra.De(codigo, "v1", new string('a', 64));
}
