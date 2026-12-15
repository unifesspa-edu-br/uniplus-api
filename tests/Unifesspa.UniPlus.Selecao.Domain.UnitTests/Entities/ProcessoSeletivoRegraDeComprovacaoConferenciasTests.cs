namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConsequenciasDoDescumprimento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Confere a publicação e a configuração das consequências de grupos de comprovação.</summary>
public sealed class ProcessoSeletivoRegraDeComprovacaoConferenciasTests
{
    private static readonly FormatosPermitidos Qualquer = FormatosPermitidos.Criar(true, null).Value!;

    private static ProcessoSeletivo NovoProcesso(OrigemCandidatos origem = OrigemCandidatos.ImportacaoExterna) =>
        ProcessoSeletivo.Criar("PS Conferências de Grupo", TiposDeProcessoDeTeste.Sisu, origem, Guid.NewGuid(), Unifesspa.UniPlus.Selecao.Domain.ValueObjects.UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

    private static FaseCronograma NovaFase(Guid tipoFaseOrigemId, bool permitePedidoDeReenvio) => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            tipoFaseOrigemId, "INSCRICAO", OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: permitePedidoDeReenvio, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    private static DocumentoExigido DocumentoQualquer(Guid faseId, PapelDoFormularioDeTeste papel = PapelDoFormularioDeTeste.Inscricao) => new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "COD", "Nome", "CAT", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(faseId, null, FormularioDeTeste.CodigoDoPapel(papel)))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []))
            .ComIndeferimento(new IndeferimentoDoDocumento(false, null, []))
            .ComRequisitos(new RequisitosDoDocumento(Qualquer, null, null, null))
            .ComDados(null)
            .Criar().Value!;

    private static BaseLegalDaComprovacao BaseLegal(StatusBaseLegal status) =>
        BaseLegalDaComprovacao.Criar("Lei 12.711/2012, art. 3º", TipoAbrangencia.Federal, status, null).Value!;

    [Fact(DisplayName = "Grupo não pode retirar acréscimo que não é oferecido")]
    public void Grupo_AcrescimoNaoOferecido_Bloqueia()
    {
        ProcessoSeletivo processo = NovoProcesso();
        FaseCronograma fase = NovaFase(Guid.CreateVersion7(), permitePedidoDeReenvio: true);
        processo.DefinirCronogramaFases([fase], [], new([])).IsSuccess.Should().BeTrue();

        RegraDeComprovacao regraDeDocumento = RegraDeComprovacao.CriarRegraDeDocumento(DocumentoQualquer(fase.Id), 0).Value!;
        RegraDeComprovacao grupo = RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, "RETIRA_O_ACRESCIMO"), 0, [BaseLegal(StatusBaseLegal.Resolvido)], [regraDeDocumento]).Value!;

        processo.DefinirDocumentosExigidosNosFormulariosMinimos([grupo]).IsSuccess.Should().BeTrue();

        DomainError? pendencia = CoerenciaDaConsequenciaDoDescumprimento.Causas(processo.Declaracao(), CadastrosDeTeste.Padrao.DadosDeModalidade, CronogramaDoProcesso.Do(processo.CronogramaFases), EtapasDoProcesso.Das(processo.Etapas)).FirstOrDefault()?.Error;

        pendencia.Should().NotBeNull();
        pendencia!.Code.Should().Be("ConsequenciasDoDescumprimento.AcrescimoNaoOferecido");
    }

    [Fact(DisplayName = "Grupo com consequência e base legal só PENDENTE reprova o verificação de conformidade")]
    public void Grupo_ComConsequenciaEBaseLegalPendente_ReprovaConformidade()
    {
        ProcessoSeletivo processo = NovoProcesso();
        FaseCronograma fase = NovaFase(Guid.CreateVersion7(), permitePedidoDeReenvio: true);
        processo.DefinirCronogramaFases([fase], [], new([])).IsSuccess.Should().BeTrue();

        RegraDeComprovacao regraDeDocumento = RegraDeComprovacao.CriarRegraDeDocumento(DocumentoQualquer(fase.Id), 0).Value!;
        RegraDeComprovacao grupo = RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, "ELIMINA_DO_PROCESSO"), 0, [BaseLegal(StatusBaseLegal.Pendente)], [regraDeDocumento]).Value!;

        processo.DefinirDocumentosExigidosNosFormulariosMinimos([grupo]).IsSuccess.Should().BeTrue();

        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Should().Contain(item => item.Codigo == "exigencias_base_legal_nao_resolvida" && !item.Ok);
    }

    [Fact(DisplayName = "Grupo com consequência e base legal RESOLVIDO aprova o verificação de conformidade")]
    public void Grupo_ComConsequenciaEBaseLegalResolvida_AprovaConformidade()
    {
        ProcessoSeletivo processo = NovoProcesso();
        FaseCronograma fase = NovaFase(Guid.CreateVersion7(), permitePedidoDeReenvio: true);
        processo.DefinirCronogramaFases([fase], [], new([])).IsSuccess.Should().BeTrue();

        RegraDeComprovacao regraDeDocumento = RegraDeComprovacao.CriarRegraDeDocumento(DocumentoQualquer(fase.Id), 0).Value!;
        RegraDeComprovacao grupo = RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, "ELIMINA_DO_PROCESSO"), 0, [BaseLegal(StatusBaseLegal.Resolvido)], [regraDeDocumento]).Value!;

        processo.DefinirDocumentosExigidosNosFormulariosMinimos([grupo]).IsSuccess.Should().BeTrue();

        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Should().Contain(item => item.Codigo == "exigencias_base_legal_nao_resolvida" && item.Ok);
    }

    [Fact(DisplayName = "Grupo é aceito na fase que não permite complementação, porque nenhuma exigência declara reenvio")]
    public void Grupo_FaseSemComplementacao_Aceita()
    {
        ProcessoSeletivo processo = NovoProcesso();
        FaseCronograma fase = NovaFase(Guid.CreateVersion7(), permitePedidoDeReenvio: false);
        processo.DefinirCronogramaFases([fase], [], new([])).IsSuccess.Should().BeTrue();

        RegraDeComprovacao regraDeDocumento = RegraDeComprovacao.CriarRegraDeDocumento(DocumentoQualquer(fase.Id), 0).Value!;
        RegraDeComprovacao grupo = RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 0, [], [regraDeDocumento]).Value!;

        processo.DefinirDocumentosExigidosNosFormulariosMinimos([grupo]).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Redefinir o cronograma com um tipo de fase que não permite complementação é aceito com exigências na fase")]
    public void Cronograma_FaseComExigenciasDeixaDePermitirComplementacao_Aceita()
    {
        ProcessoSeletivo processo = NovoProcesso();
        Guid tipoFaseOrigemId = Guid.CreateVersion7();
        FaseCronograma faseComComplementacao = NovaFase(tipoFaseOrigemId, permitePedidoDeReenvio: true);
        processo.DefinirCronogramaFases([faseComComplementacao], [], new([])).IsSuccess.Should().BeTrue();
        RegraDeComprovacao regraDeDocumento = RegraDeComprovacao.CriarRegraDeDocumento(DocumentoQualquer(faseComComplementacao.Id), 0).Value!;
        RegraDeComprovacao grupo = RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 0, [], [regraDeDocumento]).Value!;
        processo.DefinirDocumentosExigidosNosFormulariosMinimos([grupo]).IsSuccess.Should().BeTrue();

        Result resultado = processo.DefinirCronogramaFases([NovaFase(tipoFaseOrigemId, permitePedidoDeReenvio: false)], [], new([]));

        resultado.IsSuccess.Should().BeTrue();
        processo.DocumentosExigidos.Should().ContainSingle();
    }

    [Fact(DisplayName = "Regra de documento com mais de uma apresentação não impede a preparação da publicação")]
    public void RegraDeDocumentoSemGrupo_QuantidadeMinimaMaiorQueUm_NaoBloqueia()
    {
        ProcessoSeletivo processo = NovoProcesso();
        FaseCronograma fase = NovaFase(Guid.CreateVersion7(), permitePedidoDeReenvio: true);
        processo.DefinirCronogramaFases([fase], [], new([])).IsSuccess.Should().BeTrue();

        RegraDeComprovacao regraDeDocumento = RegraDeComprovacao.CriarRegraDeDocumento(DocumentoQualquer(fase.Id), 0, quantidadeMinima: 2).Value!;
        processo.DefinirDocumentosExigidosNosFormulariosMinimos([regraDeDocumento]).IsSuccess.Should().BeTrue();

        DomainError? pendencia = CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo);

        pendencia.Should().BeNull(pendencia?.Message);
    }

    [Fact(DisplayName = "Regra de documento com critério de distinção não impede a preparação da publicação")]
    public void RegraDeDocumentoSemGrupo_ComCriterioDeDistincaoDasApresentacoes_NaoBloqueia()
    {
        ProcessoSeletivo processo = NovoProcesso();
        FaseCronograma fase = NovaFase(Guid.CreateVersion7(), permitePedidoDeReenvio: true);
        processo.DefinirCronogramaFases([fase], [], new([])).IsSuccess.Should().BeTrue();

        RegraDeComprovacao regraDeDocumento = RegraDeComprovacao.CriarRegraDeDocumento(
            DocumentoQualquer(fase.Id), 0, quantidadeMinima: 1,
            criterioDeDistincao: CriterioDeDistincaoDasApresentacoes.Ocorrencia).Value!;
        processo.DefinirDocumentosExigidosNosFormulariosMinimos([regraDeDocumento]).IsSuccess.Should().BeTrue();

        DomainError? pendencia = CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo);

        pendencia.Should().BeNull(pendencia?.Message);
    }

    [Fact(DisplayName = "Regra de documento com uma apresentação e sem critério não impede a preparação da publicação")]
    public void RegraDeDocumentoSemGrupo_CardinalidadePadrao_NaoBloqueia()
    {
        ProcessoSeletivo processo = NovoProcesso();
        FaseCronograma fase = NovaFase(Guid.CreateVersion7(), permitePedidoDeReenvio: true);
        processo.DefinirCronogramaFases([fase], [], new([])).IsSuccess.Should().BeTrue();

        RegraDeComprovacao regraDeDocumento = RegraDeComprovacao.CriarRegraDeDocumento(DocumentoQualquer(fase.Id), 0).Value!;
        processo.DefinirDocumentosExigidosNosFormulariosMinimos([regraDeDocumento]).IsSuccess.Should().BeTrue();

        DomainError? pendencia = CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo);

        pendencia.Should().BeNull();
    }

    private static FaseCronograma FaseDeInscricao() => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "INSCRICAO", OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: true, coletaInscricao: true, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(
            1, Inicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [ProdutoDaFase.Criar("INSCRICAO", PapelDaPublicacaoPrevista.Definitivo)], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    private static void DefinirComposicaoFamiliarNaInscricao(ProcessoSeletivo processo, FaseCronograma fase)
    {
        GrupoColetado composicao = GrupoColetadoDeTeste.Agrupando("COMPOSICAO_FAMILIAR", 0)
            .ComOcorrencias(1, 10)
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComCampos(DadoColetadoDeTeste.Coletando("DECLARA_IRPF_MEMBRO_FAMILIA", 0).ComRotulo("Declara imposto de renda").ComObrigatoriedade(Obrigatoriedade.Sempre).Construir())
            .Construir();
        Result formulario = processo.DefinirFormulario(PapelDoFormularioDeTeste.Inscricao, fase.Id, null, FormularioDeTeste.Paginas());
        formulario.IsSuccess.Should().BeTrue(formulario.Error?.Message);
        processo.DefinirItens([], grupos: [composicao]).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Regra de documento com repetição por grupo não impede a preparação da publicação")]
    public void RegraDeDocumentoSemGrupo_GrupoDoFormularioParaRepeticao_NaoBloqueia()
    {
        ProcessoSeletivo processo = NovoProcesso(OrigemCandidatos.InscricaoPropria);
        FaseCronograma fase = FaseDeInscricao();
        processo.DefinirCronogramaFases([fase], [], new([])).IsSuccess.Should().BeTrue();
        DefinirComposicaoFamiliarNaInscricao(processo, fase);
        RegraDeComprovacao regraDeDocumento = RegraDeComprovacao.CriarRegraDeDocumento(
            DocumentoQualquer(fase.Id, PapelDoFormularioDeTeste.Inscricao), 0, grupoDoFormularioParaRepeticao: "COMPOSICAO_FAMILIAR").Value!;
        processo.DefinirDocumentosExigidosNosFormulariosMinimos([regraDeDocumento]).IsSuccess.Should().BeTrue();

        DomainError? pendencia = CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo);

        pendencia.Should().BeNull(pendencia?.Message);
    }

    [Fact(DisplayName = "Grupo com itens aplicáveis não impede a preparação da publicação")]
    public void Grupo_ComItens_NaoBloqueia()
    {
        ProcessoSeletivo processo = NovoProcesso();
        FaseCronograma fase = NovaFase(Guid.CreateVersion7(), permitePedidoDeReenvio: true);
        processo.DefinirCronogramaFases([fase], [], new([])).IsSuccess.Should().BeTrue();

        RegraDeComprovacao regraDeDocumento = RegraDeComprovacao.CriarRegraDeDocumento(DocumentoQualquer(fase.Id), 0).Value!;
        RegraDeComprovacao grupo = RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, "ELIMINA_DO_PROCESSO"), 0, [BaseLegal(StatusBaseLegal.Resolvido)], [regraDeDocumento]).Value!;
        processo.DefinirDocumentosExigidosNosFormulariosMinimos([grupo]).IsSuccess.Should().BeTrue();

        DomainError? pendencia = CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo);

        pendencia.Should().BeNull(pendencia?.Message);
    }
}
