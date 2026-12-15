namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;

public sealed class ProcessoSeletivoPublicarReferenciaTemporalDosDadosTests
{
    [Fact]
    public void Conferir_SemDadoCitado_NaoExigeReferencia()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();

        DatasDeReferenciaDosDados.Conferir(processo.Declaracao(), CadastrosDeTeste.Para(processo)).Should().BeEmpty();
    }

    [Fact]
    public void Resolver_DadoCitadoUsaReferenciaDoProcesso_DevolveData()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        Guid fase = processo.CronogramaFases.Single().Id;
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(ExigenciaCondicionalComGatilhoPorFaixaEtaria(fase), 0).Value!]);
        processo.DefinirReferenciaTemporalDados(ReferenciaTemporalDados.Criar(ReferenciaTipo.DataEspecifica, new DateOnly(2026, 1, 31), null).Value!);

        DatasDeReferenciaDosDados.Resolver(processo.Declaracao(), CadastrosDeTeste.Para(processo), TimeZoneInfo.Utc)
            .Should().ContainSingle().Which.Should().Be(new DatasDeReferenciaDosDados.DataDoDado("FAIXA_ETARIA", new DateOnly(2026, 1, 31), null));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Resolver_ReferenciaNaFase_PrefereAFase(bool comReferenciaDoProcesso)
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        FaseCronograma fase = FaseComReferencia(processo);
        FormularioDeTeste.TrocarCronograma(processo, [fase]).IsSuccess.Should().BeTrue();
        Guid faseId = processo.CronogramaFases.Single().Id;
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(ExigenciaCondicionalComGatilhoPorFaixaEtaria(faseId), 0).Value!]);
        if (comReferenciaDoProcesso)
        {
            processo.DefinirReferenciaTemporalDados(ReferenciaTemporalDados.Criar(ReferenciaTipo.DataEspecifica, new DateOnly(2026, 1, 1), null).Value!);
        }

        DatasDeReferenciaDosDados.Conferir(processo.Declaracao(), CadastrosDeTeste.Para(processo)).Should().BeEmpty();
        DatasDeReferenciaDosDados.Resolver(processo.Declaracao(), CadastrosDeTeste.Para(processo), TimeZoneInfo.Utc)
            .Should().ContainSingle().Which.Should().Be(new DatasDeReferenciaDosDados.DataDoDado("FAIXA_ETARIA", new DateOnly(2026, 2, 1), faseId));
    }

    private static FaseCronograma FaseComReferencia(ProcessoSeletivo processo)
    {
        FaseCronograma original = processo.CronogramaFases.Single();
        ReferenciaTemporalDados referencia = ReferenciaTemporalDados.Criar(ReferenciaTipo.DataEspecifica, new DateOnly(2026, 2, 1), null).Value!;
        return FaseCronograma.Criar(ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(origemId: original.TipoFaseOrigemId, codigo: original.Codigo, origemData: OrigemDataFase.NoEdital, agrupaEtapas: true, permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(1, original.Inicio, original.Fim, UnidadesDeTeste.Ceps) { ReferenciaTemporalDosDados = referencia },
            HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologa(), [BancasDeTeste.DaHomologacaoDasInscricoesDaFase()]).Value!;
    }

    [Fact]
    public void Conferir_DuasOrigensInvalidas_SomaNaOrdemDoCronograma()
    {
        ConfiguracaoDeclarada declaracao = DeclaracaoComDuasOrigensInvalidas();
        CatalogoDosDadosCitados catalogo = new(new Dictionary<string, string>
        {
            ["FAIXA_ETARIA"] = "PRIMEIRA",
            ["IDADE_MEMBRO_FAMILIA"] = "SEGUNDA",
        }, [], new Dictionary<string, IReadOnlyCollection<string>>());

        IReadOnlyList<FieldError> recusas = DatasDeReferenciaDosDados.Conferir(declaracao, CadastrosDeTeste.Padrao.ComCatalogoDosDados(catalogo));

        recusas.Select(static recusa => recusa.Error.Code).Should().Equal(
            "ProcessoSeletivo.ReferenciaTemporalDadosAusente", "ProcessoSeletivo.ReferenciaTemporalDadosFaseInexistente");
        recusas.Select(static recusa => recusa.Field).Should().Equal("coleta", "fases[0].referenciaTemporalDosDados");
    }

    private static ConfiguracaoDeclarada DeclaracaoComDuasOrigensInvalidas()
    {
        ConfiguracaoDeclarada original = NovoProcessoConforme().Declaracao();
        FaseCronograma primeira = FaseParaOrigens("PRIMEIRA", 1, null);
        ReferenciaTemporalDados inexistente = ReferenciaTemporalDados.Criar(ReferenciaTipo.FimFase, null, new Guid("11111111-1111-4111-8111-111111111111")).Value!;
        FaseCronograma segunda = FaseParaOrigens("SEGUNDA", 2, inexistente);
        DocumentoExigido faixa = ExigenciaCondicionalComGatilhoPorFaixaEtaria(primeira.Id);
        DocumentoExigido idade = ExigenciaCondicionalComGatilhoPorFaixaEtaria(segunda.Id, dado: "IDADE_MEMBRO_FAMILIA");
        return new ConfiguracaoDeclarada(original.Identidade, new CronogramaDeclarado(null, null, [segunda, primeira]), original.Avaliacao,
            original.Vagas, new ExigenciasDeclaradas([faixa, idade], []), original.Coleta, original.DivulgacaoETaxa);
    }

    private static FaseCronograma FaseParaOrigens(string codigo, int ordem, ReferenciaTemporalDados? referencia) => FaseCronograma.Reidratar(
        ChaveLocal.Criar(codigo.ToLowerInvariant()).Value!, Guid.NewGuid(),
        OrigensDoTipoDeFaseDeTeste.Da(Guid.NewGuid(), codigo, OrigemDataFase.NaExecucao, false, false, false, false),
        new DecisoesDeCronogramaDaFase(ordem, null, null, null) { ReferenciaTemporalDosDados = referencia },
        new PublicacoesDaFase([], null), []);

    [Fact(DisplayName = "No rascunho em montagem, a faixa etária citada sem referência declarada não tem data, sem recusar")]
    public void DataReferenciaDadosEmMontagem_SemReferencia_NulaSemLancar()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        Guid faseId = processo.CronogramaFases.Single().Id;
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(ExigenciaCondicionalComGatilhoPorFaixaEtaria(faseId), 0).Value!])
            .IsSuccess.Should().BeTrue();
        TimeZoneInfo fuso = TimeZoneInfo.FindSystemTimeZoneById(FusoInstitucional.ZoneId);

        ReferenciaTemporalDosDados.DataReferenciaDadosEmMontagem(processo.Declaracao(), fuso, "FAIXA_ETARIA").Should().BeNull("o rascunho ainda não declarou a referência, e a simulação não pode cair por isso");

        processo.DefinirReferenciaTemporalDados(
            ReferenciaTemporalDados.Criar(ReferenciaTipo.DataEspecifica, new DateOnly(2026, 1, 31), null).Value!)
            .IsSuccess.Should().BeTrue();
        ReferenciaTemporalDosDados.DataReferenciaDadosEmMontagem(processo.Declaracao(), fuso, "FAIXA_ETARIA").Should().Be(new DateOnly(2026, 1, 31));
    }

    [Fact(DisplayName = "DefinirReferenciaTemporalDados: fase de outro processo é recusada")]
    public void DefinirReferenciaTemporalDados_FaseDeOutroProcesso_Recusa()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        ReferenciaTemporalDados referencia = ReferenciaTemporalDados.Criar(
            ReferenciaTipo.FimFase, null, Guid.CreateVersion7()).Value!;

        Result resultado = processo.DefinirReferenciaTemporalDados(referencia);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ReferenciaTemporalDados.FaseNaoPertenceAoProcesso");
        resultado.Error.Message.Should().Be("A fase de referência da data deve ser uma das fases do cronograma do processo.");
        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("faseId");
    }

    [Fact(DisplayName = "DefinirReferenciaTemporalDados: fase do próprio cronograma é aceita (contraprova)")]
    public void DefinirReferenciaTemporalDados_FaseDoProprioProcesso_Aceita()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        Guid faseId = processo.CronogramaFases.Single().Id;
        ReferenciaTemporalDados referencia = ReferenciaTemporalDados.Criar(ReferenciaTipo.FimFase, null, faseId).Value!;

        Result resultado = processo.DefinirReferenciaTemporalDados(referencia);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.ReferenciaTemporalDados.Should().Be(referencia);
    }

    [Fact(DisplayName = "DefinirReferenciaTemporalDados: redefinir para null é aceito — presença é 0..1 (contraprova)")]
    public void DefinirReferenciaTemporalDados_Nulo_Aceita()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        Guid faseId = processo.CronogramaFases.Single().Id;
        processo.DefinirReferenciaTemporalDados(
            ReferenciaTemporalDados.Criar(ReferenciaTipo.FimFase, null, faseId).Value!)
            .IsSuccess.Should().BeTrue();

        Result resultado = processo.DefinirReferenciaTemporalDados(null);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.ReferenciaTemporalDados.Should().BeNull();
    }

    [Fact(DisplayName = "B-03: gatilho por FAIXA_ETARIA sem referência configurada é bloqueado — a guarda B-01 não mascara mais esta checagem")]
    public void Publicar_GatilhoPorFaixaEtariaSemReferencia_BloqueadoPorB03()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        Guid faseId = processo.CronogramaFases.Single().Id;
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(ExigenciaCondicionalComGatilhoPorFaixaEtaria(faseId), 0).Value!])
            .IsSuccess.Should().BeTrue();
        // Nenhuma ReferenciaTemporalDados configurada: a checagem B-03 é alcançada e recusa nomeadamente.

        Result<VersaoConfiguracao> resultado = processo.Publicar(CenarioDoEdital());

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.ReferenciaTemporalDadosAusente");
    }

    [Fact(DisplayName = "Publicar sem nenhum gatilho por FAIXA_ETARIA não é afetado pela pendência B-03 (contraprova)")]
    public void Publicar_SemGatilhoPorFaixaEtaria_NaoBloqueiaPorReferenciaTemporalDados()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        Guid faseId = processo.CronogramaFases.Single().Id;
        processo.DefinirReferenciaTemporalDados(
            ReferenciaTemporalDados.Criar(ReferenciaTipo.FimFase, null, faseId).Value!)
            .IsSuccess.Should().BeTrue();

        Result<VersaoConfiguracao> resultado = processo.Publicar(CenarioDoEdital());

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact(DisplayName = "B-03: FIM_FASE apontando para fase sem Fim definido bloqueia publicação")]
    public void Publicar_FimFaseSemExtremoDefinido_BloqueadoPorB03()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        Guid faseSemExtremoId = AcrescentarFaseSemExtremo(processo);
        Guid faseComEtapaId = processo.CronogramaFases.Single(f => f.Ordem == 1).Id;
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(ExigenciaCondicionalComGatilhoPorFaixaEtaria(faseComEtapaId), 0).Value!])
            .IsSuccess.Should().BeTrue();
        processo.DefinirReferenciaTemporalDados(
            ReferenciaTemporalDados.Criar(ReferenciaTipo.FimFase, null, faseSemExtremoId).Value!)
            .IsSuccess.Should().BeTrue();

        Result<VersaoConfiguracao> resultado = processo.Publicar(CenarioDoEdital());

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.ReferenciaTemporalDadosExtremoAusente");
    }

    /// <summary>
    /// O único caminho que resta até o B-03, e o motivo de ele continuar
    /// existindo.
    /// </summary>
    /// <remarks>
    /// Os outros dois caminhos foram fechados por gates que rodam antes: com inscrição própria,
    /// a ausência de fase de coleta é recusada por <c>InscricaoPropriaSemFaseDeColeta</c>; com
    /// fase de coleta presente, a falta de janela é recusada por
    /// <c>FaseQueColetaInscricaoSemJanela</c>. Sobra a importação externa, que legitimamente não
    /// tem fase de coleta e ainda assim aceita declarar FIM_INSCRICAO —
    /// <c>DefinirReferenciaTemporalDados</c> não guarda contra isso.
    /// </remarks>
    [Fact(DisplayName = "B-03: FIM_INSCRICAO sem nenhuma fase que colete inscrição bloqueia publicação")]
    public void Publicar_FimInscricaoSemFaseComFimDefinido_BloqueadoPorB03()
    {
        ProcessoSeletivo processo = NovoProcessoConforme(OrigemCandidatos.ImportacaoExterna);
        Guid faseColetaId = DefinirCronogramaSemFaseDeColeta(processo);
        processo.DefinirFormulario(PapelDoFormularioDeTeste.Habilitacao, faseColetaId, null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)).IsSuccess.Should().BeTrue();
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(ExigenciaCondicionalComGatilhoPorFaixaEtaria(faseColetaId, PapelDoFormularioDeTeste.Habilitacao), 0).Value!])
            .IsSuccess.Should().BeTrue();
        processo.DefinirReferenciaTemporalDados(
            ReferenciaTemporalDados.Criar(ReferenciaTipo.FimInscricao, null, null).Value!)
            .IsSuccess.Should().BeTrue();

        Result<VersaoConfiguracao> resultado = processo.Publicar(CenarioDoEdital());

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.ReferenciaTemporalDadosFimInscricaoIndisponivel");
    }

    [Fact(DisplayName = "B-03: FIM_INSCRICAO com mais de uma fase de coleta resolve pela menor Ordem, não pela ordem de inserção")]
    public void ResolverDataReferenciaDados_FimInscricaoComDuasFasesDeColeta_ResolvePelaMenorOrdem()
    {
        ProcessoSeletivo processo = ProcessoComDuasFasesDeColeta();

        ReferenciaTemporalDosDados.ResolverDataReferenciaDados(processo.Declaracao(), TimeZoneInfo.FindSystemTimeZoneById(FusoInstitucional.ZoneId), "FAIXA_ETARIA").Should().Be(new DateOnly(2026, 1, 15),
            "a fase de Ordem 1 (Fim 2026-01-15) precisa vencer a de Ordem 2 (Fim 2026-01-25) por Ordem — se a " +
            "escolha dependesse da ordem de inserção em _cronogramaFases, a reidratação (sempre ordenada por " +
            "Ordem) poderia resolver outra data e quebrar o round-trip");
    }

    [Fact(DisplayName = "B-03: ResolverDataReferenciaDados converte para o fuso institucional — um Fim de madrugada em UTC cai no dia anterior local")]
    public void ResolverDataReferenciaDados_FimDeMadrugadaEmUtc_ResolveODiaAnteriorNoFusoInstitucional()
    {
        ProcessoSeletivo processo = ProcessoComReferenciaAoFimDeMadrugada();

        ReferenciaTemporalDosDados.ResolverDataReferenciaDados(processo.Declaracao(), TimeZoneInfo.FindSystemTimeZoneById(FusoInstitucional.ZoneId), "FAIXA_ETARIA").Should().Be(new DateOnly(2026, 3, 1),
            "o Fim (2026-03-02T01:30:00Z) convertido para o fuso institucional (America/Belem, UTC-3, sem DST) é 2026-03-01T22:30 — o dia LOCAL, não o dia UTC");
    }

    private static DocumentoExigido ExigenciaCondicionalComGatilhoPorFaixaEtaria(
        Guid exigidoNaFaseId, PapelDoFormularioDeTeste papel = PapelDoFormularioDeTeste.Inscricao, string dado = "FAIXA_ETARIA")
    {
        CondicaoGatilho condicao = CondicaoGatilho.Criar(
            0, dado, Operador.MaiorIgual, JsonSerializer.SerializeToElement(18)).Value!;
        return new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "DECLARACAO_MAIORIDADE", "Declaração de maioridade", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(exigidoNaFaseId, null, FormularioDeTeste.CodigoDoPapel(papel)))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(Aplicabilidade.Condicional, [condicao]))
            .ComIndeferimento(new IndeferimentoDoDocumento(true, null, [BaseLegalResolvidaQualquer()]))
            .ComRequisitos(new RequisitosDoDocumento(FormatosPermitidos.Criar(true, null).Value!, null, new PrazoDeEmissaoBuilder().SemPrazo().Construir(), new ValidadeDoDocumentoBuilder().NaoExige().Construir()))
            .ComDados(null)
            .Criar().Value!;
    }

    /// <summary>Acrescenta ao cronograma conforme uma segunda fase NA_EXECUCAO (sem janela) — a única forma de ter uma fase sem Fim, já que NO_EDITAL exige janela (CA-07).</summary>
    private static Guid AcrescentarFaseSemExtremo(ProcessoSeletivo processo)
    {
        FaseCronograma semExtremo = FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(origemId: Guid.CreateVersion7(), codigo: "HOMOLOGACAO_INSCRICOES", origemData: OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(Ordem: 2, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(Produtos: [ProdutoDaFase.Criar("RESULTADO_HOMOLOGACAO", PapelDaPublicacaoPrevista.Definitivo)], RegraRecurso: null),
            bancasRequeridas: []).Value!;
        FormularioDeTeste.TrocarCronograma(processo, [FaseConforme(), semExtremo]).IsSuccess.Should().BeTrue();
        return semExtremo.Id;
    }

    /// <summary>
    /// Cronograma SEM nenhuma fase que colete inscrição, com o resultado numa fase NO_EDITAL.
    /// </summary>
    /// <remarks>
    /// Um cronograma com a coleta numa fase NA_EXECUCAO sem janela não serve de cenário: a fase
    /// que coleta inscrição exige janela, e a recusa dela roda no gate do cronograma, ANTES do
    /// B-03. O teste continuaria verde recusando pelo motivo errado.
    /// <para>
    /// O caminho que sobrou para alcançar o B-03 é este: nenhuma fase de coleta, com FIM_INSCRICAO
    /// declarado assim mesmo — <c>DefinirReferenciaTemporalDados</c> não guarda contra isso, e é
    /// por isso que o gate segue sendo a única barreira. Sem ele,
    /// <c>ResolverDataReferenciaDados</c> lança e o 422 vira 500.
    /// </para>
    /// </remarks>
    private static Guid DefinirCronogramaSemFaseDeColeta(ProcessoSeletivo processo)
    {
        FaseCronograma resultado = FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(origemId: Guid.CreateVersion7(), codigo: "RESULTADO_FINAL", origemData: OrigemDataFase.NoEdital, agrupaEtapas: true, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(Ordem: 2, Inicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologaComRecurso(formularioCodigo: ApoioConformidadePublicabilidadeEstrutural.FormularioDoRecurso),
            bancasRequeridas: HomologacaoDasInscricoesDeTeste.BancasDaFaseQueHomologaComRecurso()).Value!;
        FormularioDeTeste.TrocarCronograma(processo, [resultado]).IsSuccess.Should().BeTrue();
        ApoioConformidadePublicabilidadeEstrutural.DeclararFormularioDoRecurso(processo, resultado);
        ContagemDePrazosDeTeste.DeclararConvencao(processo);
        return resultado.Id;
    }

    private static FaseCronograma ColetaNaPrimeiraQuinzena()
    {
        FaseCronograma coletaOrdem1 = FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(origemId: Guid.CreateVersion7(), codigo: "INSCRICAO_AC", origemData: OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(Ordem: 1, Inicio: new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(Produtos: [], RegraRecurso: null),
            bancasRequeridas: []).Value!;
        return coletaOrdem1;
    }


    private static FaseCronograma ColetaNaSegundaQuinzena()
    {
        FaseCronograma coletaOrdem2 = FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(origemId: Guid.CreateVersion7(), codigo: "INSCRICAO_REMANEJAMENTO", origemData: OrigemDataFase.NoEdital, agrupaEtapas: true, permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(Ordem: 2, Inicio: new DateTimeOffset(2026, 1, 20, 12, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 1, 25, 12, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologa(),
            bancasRequeridas: [BancasDeTeste.DaHomologacaoDasInscricoesDaFase()]).Value!;
        return coletaOrdem2;
    }


    private static FaseCronograma FaseComFimDeMadrugadaEmUtc()
    {
        FaseCronograma faseComVirada = FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(origemId: Guid.CreateVersion7(), codigo: "RESULTADO_PRELIMINAR", origemData: OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(Ordem: 2, Inicio: new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 3, 2, 1, 30, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(Produtos: [], RegraRecurso: null),
            bancasRequeridas: []).Value!;
        return faseComVirada;
    }


    private static ProcessoSeletivo ProcessoComDuasFasesDeColeta()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        // Insere a fase de Ordem 2 ANTES da de Ordem 1 — _cronogramaFases preserva a ordem
        // de ENTRADA de DefinirCronogramaFases, diferente do envelope (sempre ordenado por
        // Ordem). Se a resolução dependesse dessa ordem de inserção, pegaria a fase errada.
        FormularioDeTeste.TrocarCronograma(processo, [ColetaNaSegundaQuinzena(), ColetaNaPrimeiraQuinzena()]).IsSuccess.Should().BeTrue();
        // A exigência fica na fase em que o formulário de inscrição é respondido: a conferência recusa a de outra fase.
        Guid faseDoFormularioId = processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.FaseId!.Value;

        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(ExigenciaCondicionalComGatilhoPorFaixaEtaria(faseDoFormularioId), 0).Value!])
            .IsSuccess.Should().BeTrue();
        processo.DefinirReferenciaTemporalDados(
            ReferenciaTemporalDados.Criar(ReferenciaTipo.FimInscricao, null, null).Value!)
            .IsSuccess.Should().BeTrue();
        return processo;
    }


    private static ProcessoSeletivo ProcessoComReferenciaAoFimDeMadrugada()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();

        FaseCronograma faseComVirada = FaseComFimDeMadrugadaEmUtc();
        // O cronograma precede a exigência que referencia suas fases.
        FormularioDeTeste.TrocarCronograma(processo, [FaseConforme(), faseComVirada]).IsSuccess.Should().BeTrue();
        Guid faseComEtapaId = processo.CronogramaFases.Single(f => f.Ordem == 1).Id;
        Guid faseComViradaId = processo.CronogramaFases.Single(f => f.Ordem == 2).Id;

        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(ExigenciaCondicionalComGatilhoPorFaixaEtaria(faseComEtapaId), 0).Value!])
            .IsSuccess.Should().BeTrue();
        processo.DefinirReferenciaTemporalDados(
            ReferenciaTemporalDados.Criar(ReferenciaTipo.FimFase, null, faseComViradaId).Value!)
            .IsSuccess.Should().BeTrue();
        return processo;
    }

}
