namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Publicacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O processo conforme do cenário de congelamento por assunto, em rascunho, com o cronograma de três fases, uma etapa que exige
/// correção independente e uma exigência documental, e as operações do domínio que introduzem, um a um, os defeitos da declaração.
/// </summary>
internal static class ProcessoParaCongelarPorAssunto
{
    internal const string ResultadoClassificacao = "RESULTADO_CLASSIFICACAO";
    internal const string AtoSemPapel = "ATO_SEM_PAPEL";
    internal const string CodigoDaFaseDoRecurso = "RESULTADO_PRELIMINAR";
    private const string CodigoDoFormularioDoRecurso = "RECURSO_PRELIMINAR";

    private static readonly DateTimeOffset Agora = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid ProdutoPreliminar = new("77770000-0000-4000-8000-000000000003");
    private static readonly Guid ProdutoPreliminarFinal = new("77770000-0000-4000-8000-000000000004");

    internal static ProcessoSeletivo Criar()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(
            regraDeAplicabilidade: RegrasDeAplicabilidadeDeTeste.DaNatureza(NaturezaLegalModalidade.CotaReservada));
        RegrasDeAplicabilidadeDeTeste.DerivarOQueAOpcaoPelasCotasCita(processo);
        FormularioDeTeste.TrocarCronograma(processo, Cronograma()).IsSuccess.Should().BeTrue();
        DeclararFormularioDoRecurso(processo);
        FormularioDoRecursoDeTeste.Definir(processo, processo.CronogramaFases[2].Id);
        processo.DefinirAlgoritmoContagemPrazo(Regra(ConvencaoDeContagemDoPrazo.AvancaDataUtil.Codigo(), 'e')).IsSuccess.Should().BeTrue();
        EtapaProcesso etapa = EtapaDeCorrecaoIndependenteDeTeste.Criar();
        ConferenciasDasBancasPorChave conferencias = new(etapa.Bancas.Select(static banca =>
            new ConferenciaDaBancaDeclarada(banca.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.CreateVersion7())], [])));
        Gravar(processo.DefinirEtapas([.. processo.Etapas, etapa], conferencias));
        ExigirDocumento(processo, Aplicabilidade.Geral, consequencia: null);

        return processo;
    }

    private static void DeclararFormularioDoRecurso(ProcessoSeletivo processo) =>
        Gravar(processo.DefinirFormulario(new FormularioDeclarado(CodigoDoFormulario.Criar(CodigoDoFormularioDoRecurso).Value!,
                processo.CronogramaFases.Single(static fase => fase.Codigo == CodigoDaFaseDoRecurso).Id, false), null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio));

    internal static void ExigirDocumento(ProcessoSeletivo processo, Aplicabilidade aplicabilidade, string? consequencia)
    {
        DocumentoExigidoBuilder construtor = new DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "IDENTIDADE", "Documento de identidade", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(processo.CronogramaFases[0].Id, null, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao)))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(aplicabilidade, []))
            .ComIndeferimento(new IndeferimentoDoDocumento(true, consequencia, [DocumentoExigidoBaseLegal.Criar("Lei 12.711/2012, art. 3º", TipoAbrangencia.InternaEdital, StatusBaseLegal.Resolvido, null).Value!]))
            .ComRequisitos(new RequisitosDoDocumento(FormatosPermitidos.Criar(true, null).Value!, null, new PrazoDeEmissaoBuilder().SemPrazo().Construir(), new ValidadeDoDocumentoBuilder().NaoExige().Construir()))
            .ComDados(null);
        DocumentoExigido exigencia = aplicabilidade == Aplicabilidade.Condicional ? construtor.Reidratar() : construtor.Criar().Value!;

        Gravar(processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!]));
    }

    internal static void RegravarFaseDoRecurso(ProcessoSeletivo processo, Func<FaseReidratadaBuilder, FaseReidratadaBuilder> diferenca)
    {
        FaseCronograma regravada = diferenca(FaseReidratadaBuilder.De(processo.CronogramaFases.Single(static f => f.Codigo == CodigoDaFaseDoRecurso))).Montar();

        Gravar(processo.DefinirCronogramaFases([.. processo.CronogramaFases.Select(f => f.Codigo == CodigoDaFaseDoRecurso ? regravada : f)], [], new([])));
    }

    internal static void ComModalidadeQueSegueACascataSemCascata(ProcessoSeletivo processo)
    {
        ConfiguracaoDistribuicaoVagas oferta = processo.DistribuicaoVagas.Single();
        ModalidadeSelecionada cota = ModalidadeSelecionada.Criar(
            ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.CotaReservada, ComposicaoVagasModalidade.RestanteDasVagasOfertadas)
                with
            {
                BaseLegal = "Res. Unifesspa 532/2021",
                RegraDeAplicabilidade = RegrasDeAplicabilidadeDeTeste.DaNatureza(NaturezaLegalModalidade.CotaReservada),
                RegraRemanejamento = RegraRemanejamentoModalidade.SegueOrdemDeRemanejamento,
            },
            40).Value!;

        Gravar(processo.DefinirDistribuicaoVagas([ProcessoConformeFactory.Oferta(oferta.OfertaCursoOrigemId, modalidade: cota)], DadosDeModalidadeDeTeste.DoCatalogo));
    }

    internal static EtapaProcesso EtapaDeProva(string nome, int ordem, string? faseCodigo) =>
        ApoioDeEtapaReidratada.DeProvaObjetiva(Guid.CreateVersion7(), nome, ordem, faseCodigo, 1m);

    internal static FaseCronograma FaseComPeriodoInvertido() =>
        FaseReidratadaBuilder.De(new ModeloDeFase("FASE_DO_PERIODO", 99).Criar()).ComPeriodo(Agora, Agora.AddDays(-1)).Montar();

    internal static ReferenciaRegra Regra(string codigo, char semente) =>
        ReferenciaRegra.De(codigo, "v1", new string(semente, 64));

    private static void Gravar(Result gravacao) => gravacao.IsSuccess.Should().BeTrue(gravacao.Error?.Message);

    private static FaseCronograma[] Cronograma() => [FaseDeInscricao(), FasePreliminarComRecurso(), FaseDoResultadoFinal()];

    private static FaseCronograma FaseDeInscricao() => FaseCronograma.Criar(ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "INSCRICAO", OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(
            1, Inicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(-3)), Fim: new DateTimeOffset(2026, 1, 31, 23, 59, 59, TimeSpan.FromHours(-3)), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    private static FaseCronograma FasePreliminarComRecurso() => FaseCronograma.Criar(ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), CodigoDaFaseDoRecurso, OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(2, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(
            Produtos:
            [
                ProdutoDaFase.Reidratar(ProdutoPreliminar, ResultadoClassificacao, PapelDaPublicacaoPrevista.Preliminar),
                ProdutoDaFase.Criar(ResultadoClassificacao, PapelDaPublicacaoPrevista.Definitivo),
            ],
            RegraRecurso: RegraRecursoFase.Criar(
                Regra(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), 'd'),
                ParametrosDoRecursoDeTeste.Declarados(2m, UnidadePrazo.DiasUteis) with { FormularioCodigo = CodigoDoFormularioDoRecurso },
                ProdutoPreliminar).Value!),
        bancasRequeridas: [BancasDeTeste.DeRecursosDaFase()]).Value!;

    private static FaseCronograma FaseDoResultadoFinal() => FaseCronograma.Criar(ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "RESULTADO_FINAL", OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(3, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(
            Produtos: [
                ProdutoDaFase.Reidratar(ProdutoPreliminarFinal, ResultadoClassificacao, PapelDaPublicacaoPrevista.Preliminar),
                ProdutoDaFase.Criar(ResultadoClassificacao, PapelDaPublicacaoPrevista.Definitivo),
                ProdutoDaFase.Criar(AtoSemPapel, null),
            ],
            RegraRecurso: HomologacaoDasInscricoesDeTeste.RegraDeRecurso(ProdutoPreliminarFinal, formularioCodigo: HomologacaoDasInscricoesDeTeste.FormularioDoRecurso),
            HomologacaoDasInscricoesDeTeste.TiposDeDecisao,
            HomologacaoDasInscricoesDeTeste.RegraSemCondicao(ResultadoClassificacao)),
        bancasRequeridas: [BancasDeTeste.DaHomologacaoDasInscricoesDaFase(), BancasDeTeste.DeRecursosDaFase()]).Value!;
}
