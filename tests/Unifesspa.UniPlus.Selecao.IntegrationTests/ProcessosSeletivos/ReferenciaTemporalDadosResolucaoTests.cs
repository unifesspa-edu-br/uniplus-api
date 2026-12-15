namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

/// <summary>
/// <c>dataReferenciaDados</c> — a <see cref="DateOnly"/> resolvida e congelada no
/// envelope 1.2 a partir da política <see cref="ReferenciaTemporalDados"/> (B-03).
/// Complementa <c>ProcessoSeletivoPublicarTests</c> (que prova os bloqueios
/// de publicação quando a resolução falha) com o caso em que ela FUNCIONA: cada
/// congelamento resolve a política vigente NO MOMENTO em que congela, e uma retificação
/// que muda a política depois não reabre nem altera o que já foi congelado.
/// </summary>
/// <remarks>A projeção é pura (ADR-0109 D6) — esta suíte não precisa de banco.</remarks>
public sealed class ReferenciaTemporalDadosResolucaoTests
{
    private static readonly SnapshotPublicacaoCanonicalizer Canonicalizer = new();
    private static readonly string HashFixo = new('a', 64);

    private static DadosEdital DadosDeReferencia() => DadosEdital.Criar(
        numero: "001/2026",
        periodoInscricaoInicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(-3)),
        periodoInscricaoFim: new DateTimeOffset(2026, 1, 31, 23, 59, 59, TimeSpan.FromHours(-3)),
        documentoEditalId: Guid.CreateVersion7()).Value!;

    private static FaseCronograma FaseDeResultadoFinal() => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            origemId: Guid.CreateVersion7(), codigo: "RESULTADO_FINAL", origemData: OrigemDataFase.NoEdital, agrupaEtapas: true, permitePedidoDeReenvio: false, coletaInscricao: true,
            coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(
            Ordem: 1, Inicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Definitivo)], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    private static ProcessoSeletivo NovoProcessoConformeComGatilhoPorFaixaEtaria(out Guid faseId)
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("PS ReferenciaTemporalDados 2026", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(), Unifesspa.UniPlus.Selecao.Domain.ValueObjects.UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

        DefinirAtendimentoEDistribuicao(processo);
        DefinirClassificacao(processo);

        FaseCronograma fase = FaseDeResultadoFinal();
        processo.DefinirCronogramaFases([fase], [], new([])).IsSuccess.Should().BeTrue();
        DefinirEtapa(processo);
        faseId = fase.Id;

        DefinirExigencia(processo, faseId);

        return processo;
    }

    private static void DefinirAtendimentoEDistribuicao(ProcessoSeletivo processo)
    {
        processo.DefinirAtendimentoEspecializado(
            AtendimentoEspecializado.Criar([], [], []).Value!).IsSuccess.Should().BeTrue();
        DefinirDistribuicao(processo);
    }

    private static void DefinirDistribuicao(ProcessoSeletivo processo)
    {
        ModalidadeSelecionada modalidade = ModalidadeAmpla();
        ConfiguracaoDistribuicaoVagas distribuicao = ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
            new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = 40, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = ReferenciaRegra.De(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), "v1", HashFixo), Modalidades = [modalidade] },
            new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;
        processo.DefinirDistribuicaoVagas([distribuicao], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
    }

    private static ModalidadeSelecionada ModalidadeAmpla() => ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with { RegraRemanejamento = null, BaseLegal = "Res. Unifesspa 532/2021" }, 40).Value!;

    private static void DefinirClassificacao(ProcessoSeletivo processo)
    {
        processo.DefinirClassificacao(ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = ReferenciaRegra.De(RegraDeCalculoDaNota.ClassificacaoImportada.Codigo(), "v1", HashFixo),
            RegraOrdemAlocacao = ReferenciaRegra.De(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), "v1", HashFixo),
        }).Value!).IsSuccess.Should().BeTrue();
        processo.DefinirOpcoesDeCurso(new(1, false)).IsSuccess.Should().BeTrue();
    }

    private static void DefinirEtapa(ProcessoSeletivo processo)
    {
        processo.DefinirEtapas([
            EtapaProcesso.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("etapa").Value!,
                new IdentificacaoDaEtapa(Nome: "Prova Objetiva", Carater: CaraterEtapa.Classificatoria, TipoEtapa: TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "PROVA_OBJETIVA", "Prova Objetiva", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!, Ordem: 1, FaseCodigo: "RESULTADO_FINAL"),
                new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: null, PassoDoLancamento: null, FormaDeAvaliacao: null, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!,
        ], new([])).IsSuccess.Should().BeTrue();
    }

    private static void DefinirExigencia(ProcessoSeletivo processo, Guid faseId)
    {
        CondicaoGatilho condicao = CondicaoGatilho.Criar(
            0, "FAIXA_ETARIA", Operador.MaiorIgual, JsonSerializer.SerializeToElement(18)).Value!;
        DocumentoExigidoBaseLegal baseLegal = DocumentoExigidoBaseLegal.Criar(
            "Lei 12.711/2012, art. 3º", TipoAbrangencia.InternaEdital, StatusBaseLegal.Resolvido, null).Value!;
        DocumentoExigido exigencia = ExigenciaDeMaioridade(faseId, condicao, baseLegal);
        processo.DefinirDocumentosExigidosNosFormulariosMinimos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!]).IsSuccess.Should().BeTrue();
    }

    private static DocumentoExigido ExigenciaDeMaioridade(Guid faseId, CondicaoGatilho condicao, DocumentoExigidoBaseLegal baseLegal) =>
        DocumentoExigido.Criar(
            Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("exigencia_declaracao_maioridade").Value!,
            new DocumentoExigidoDeclarado(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "DECLARACAO_MAIORIDADE", "Declaração de maioridade", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal),
                new MomentoDaExigencia(faseId, null, FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Inscricao)),
                new AplicabilidadeDaExigencia(Aplicabilidade.Condicional, [condicao]),
                new IndeferimentoDoDocumento(true, null, [baseLegal]),
                RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(true, null).Value!),
                null)).Value!;

    private static SnapshotCanonico Canonicalizar(ProcessoSeletivo processo) =>
        Canonicalizer.Canonicalizar(new EntradaCanonicalizacao(processo, DadosDeReferencia(), HashFixo, FusoInstitucional.ZoneId, Retificacao: null, Conformidade: null, DadosDeCatalogo: new DadosDeCatalogoDaConfiguracaoPublicada(ValoresSelecionaveisCongelados: CatalogoDoConjuntoBasico.ComValoresCongelados(), TiposDeAtoCongelados: TiposDeAtoCongeladosDeTeste.Dos(processo), DadosDerivadosCongelados: DadosDerivadosCongeladosDeTeste.Padrao))
        {
            DatasDeReferenciaDosDados = [new("FAIXA_ETARIA", ReferenciaTemporalDosDados.ResolverDataReferenciaDados(processo.Declaracao(), TimeZoneInfo.FindSystemTimeZoneById(FusoInstitucional.ZoneId), "FAIXA_ETARIA")!.Value, null)],
        });

    private static string? DataReferenciaDados(SnapshotCanonico snapshot)
    {
        JsonObject envelope = JsonNode.Parse(System.Text.Encoding.UTF8.GetString(snapshot.Bytes))!.AsObject();
        return envelope["documentosExigidos"]!["datasDeReferenciaDosDados"]!.AsArray()
            .SingleOrDefault(static item => item!["dado"]!.GetValue<string>() == "FAIXA_ETARIA")?["data"]?.GetValue<string>();
    }

    [Fact(DisplayName = "B-03: uma retificação que muda a política de ReferenciaTemporalDados não altera a data de referência já congelada de uma versão anterior")]
    public void RetificacaoMudaPolitica_PreservaDataReferenciaDadosCongeladaDaVersaoAnterior()
    {
        ProcessoSeletivo processo = NovoProcessoConformeComGatilhoPorFaixaEtaria(out _);
        processo.DefinirReferenciaTemporalDados(
            ReferenciaTemporalDados.Criar(ReferenciaTipo.DataEspecifica, new DateOnly(2026, 1, 15), null).Value!).IsSuccess.Should().BeTrue();

        SnapshotCanonico congeladoV1 = Canonicalizar(processo);
        DataReferenciaDados(congeladoV1).Should().Be("2026-01-15");

        ConferirDataDaRetificacao(processo);

        DataReferenciaDados(congeladoV1).Should().Be("2026-01-15",
            "B-03: cada VersaoConfiguracao congela sua PRÓPRIA política — o envelope V1, já congelado, é " +
            "imutável (ADR-0104); a retificação que mudou a política para produzir V2 não o reabre nem o altera");
    }

    private static void ConferirDataDaRetificacao(ProcessoSeletivo processo)
    {
        // Retificação: a política muda para uma DATA_ESPECIFICA diferente.
        processo.DefinirReferenciaTemporalDados(
            ReferenciaTemporalDados.Criar(ReferenciaTipo.DataEspecifica, new DateOnly(2026, 2, 20), null).Value!).IsSuccess.Should().BeTrue();

        SnapshotCanonico congeladoV2 = Canonicalizar(processo);
        DataReferenciaDados(congeladoV2).Should().Be("2026-02-20",
            "pré-condição: o congelamento SEGUINTE resolve a política vigente no momento em que congela");
    }
}
