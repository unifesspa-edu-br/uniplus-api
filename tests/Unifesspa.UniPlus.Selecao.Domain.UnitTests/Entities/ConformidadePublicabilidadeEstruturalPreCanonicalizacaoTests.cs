namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Reflection;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Desempate;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioConformidadePublicabilidadeEstrutural;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDasCotasFederaisNaConformidade;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosDocumentosExigidosDoProcessoSeletivo;

public sealed class ConformidadePublicabilidadeEstruturalPreCanonicalizacaoTests
{
    private static FaseCronograma FaseDeHomologacao() => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "HOMOLOGACAO_INSCRICOES", OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(
            2, Inicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    private static void ReferenciarOFimDaFase(ProcessoSeletivo processo, FaseCronograma fase) =>
        processo.DefinirReferenciaTemporalDados(
            ReferenciaTemporalDados.Criar(ReferenciaTipo.FimFase, null, fase.Id).Value!)
            .IsSuccess.Should().BeTrue();

    private static void ExigirDeclaracaoDeMaioridade(ProcessoSeletivo processo, Guid faseId)
    {
        DocumentoExigido exigencia = new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "DECLARACAO_MAIORIDADE", "Declaração de maioridade", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(faseId, null, FormularioDeTeste.FormularioDaInscricao))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(Aplicabilidade.Condicional, [GatilhoFaixaEtaria()]))
            .ComIndeferimento(new IndeferimentoDoDocumento(true, null, [BaseLegalResolvida()]))
            .ComRequisitos(new RequisitosDoDocumento(FormatosPermitidos.Criar(true, null).Value!, null, new PrazoDeEmissaoBuilder().SemPrazo().Construir(), new ValidadeDoDocumentoBuilder().NaoExige().Construir()))
            .ComDados(null)
            .Criar().Value!;
        processo.DefinirDocumentosExigidosNosFormulariosMinimos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!])
            .IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Pré-canonicalização: referência temporal aponta para fase removida depois — item vermelho e Publicar recusa com ReferenciaTemporalDadosFaseInexistente")]
    public void PreCanon_ReferenciaTemporalDadosFaseInexistente()
    {
        ProcessoSeletivo processo = ProcessoComReferenciaAFaseRemovida();

        SoEstesItensVermelhos(processo, "referencia_temporal_fase_fora_do_cronograma");

        ExigirPublicacaoRecusada(processo, "ProcessoSeletivo.ReferenciaTemporalDadosFaseInexistente");
    }

    private static FaseCronograma FaseDeHomologacaoNaOrdem2() => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "HOMOLOGACAO_INSCRICOES", OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(2, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [ProdutoDaFase.Criar("RESULTADO_HOMOLOGACAO", PapelDaPublicacaoPrevista.Definitivo)], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    [Fact(DisplayName = "Pré-canonicalização: referência temporal aponta para fase sem o extremo definido — item vermelho e Publicar recusa com ReferenciaTemporalDadosExtremoAusente")]
    public void PreCanon_ReferenciaTemporalDadosExtremoAusente()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        FaseCronograma faseSemExtremo = FaseDeHomologacaoNaOrdem2();
        FaseCronograma faseDoRecurso = FaseBaseDaImportacao();
        TrocarCronogramaComFormularioDoRecurso(processo, [faseDoRecurso, faseSemExtremo], faseDoRecurso);

        Guid faseComExigenciaId = processo.CronogramaFases.Single(f => f.Ordem == 1).Id;
        ExigirDeclaracaoDeMaioridade(processo, faseComExigenciaId);

        ReferenciarOFimDaFase(processo, faseSemExtremo);

        SoEstesItensVermelhos(processo, "referencia_temporal_extremo_da_fase_ausente");

        ExigirPublicacaoRecusada(processo, "ProcessoSeletivo.ReferenciaTemporalDadosExtremoAusente");
    }

    [Fact(DisplayName = "Pré-canonicalização: FIM_INSCRICAO sem fase de coleta com Fim definido — item vermelho e Publicar recusa com ReferenciaTemporalDadosFimInscricaoIndisponivel")]
    public void PreCanon_ReferenciaTemporalDadosFimInscricaoIndisponivel()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        Guid faseId = processo.CronogramaFases.Single(static f => !f.ColetaInscricao).Id;
        ExigirDeclaracaoDeMaioridade(processo, faseId);
        // FaseBase() não coleta inscrição — nenhuma fase resolve FIM_INSCRICAO.
        processo.DefinirReferenciaTemporalDados(
            ReferenciaTemporalDados.Criar(ReferenciaTipo.FimInscricao, null, null).Value!)
            .IsSuccess.Should().BeTrue();

        SoEstesItensVermelhos(processo, "referencia_temporal_fim_inscricao_indisponivel");

        ExigirPublicacaoRecusada(processo, "ProcessoSeletivo.ReferenciaTemporalDadosFimInscricaoIndisponivel");
    }

    [Fact(DisplayName = "Pré-canonicalização: regra de derivação cita dado que o processo não coleta nem deriva — item vermelho e Publicar recusa com DadoColetadoErrorCodes.PrecondicaoCitaDadoNaoColetado")]
    public void PreCanon_RegraDeDerivacaoCitaDadoNaoColetado()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        CondicaoRegraDerivacao condicao = CondicaoRegraDerivacao.Criar(
            1, "BOGUS", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
        RegraDerivacaoConfigurada regra = RegraDerivacaoConfigurada.Criar(0, "X", [condicao]).Value!;
        ConfiguracaoDerivacaoDado configuracao = ConfiguracaoDerivacaoDado.Criar("D1", [regra]).Value!;
        processo.DefinirRegrasDerivacao([configuracao]).IsSuccess.Should().BeTrue(
            "a definição isolada só valida forma e unicidade — não conhece o universo de dados do processo");

        SoEstesItensVermelhos(processo, "derivacao_dados_citados_inexistentes");

        ExigirPublicacaoRecusada(processo, DadoColetadoErrorCodes.PrecondicaoCitaDadoNaoColetado);
    }

    [Fact(DisplayName = "Pré-canonicalização: dado coletável CONDICAO_ATENDIMENTO sem nenhuma condição ofertada — item vermelho e Publicar recusa com DadoColetadoSemValoresOfertados")]
    public void PreCanon_DadoColetadoCondicaoAtendimentoSemValoresOfertados()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        // ProcessoConforme já oferta atendimento vazio (sem condições) — só falta o dado coletável.
        DadoColetado dado = DadoColetadoDeTeste.Coletando("CONDICAO_ATENDIMENTO", 0)
            .ComRotulo("Você se enquadra em alguma condição de atendimento?")
            .DoTipo(TipoDeCampo.EscolhaMultipla)
            .Construir();
        processo.DefinirItensNaFaseDaImportacao([dado]).IsSuccess.Should().BeTrue();

        VermelhosForaDoFormulario(processo).Should().ContainSingle()
            .Which.Codigo.Should().Be("dado_coletavel_sem_valores_ofertados");

        ExigirPublicacaoRecusada(processo, "ProcessoSeletivo.DadoColetadoSemValoresOfertados");
    }

    [Fact(DisplayName = "TIPO_DEFICIENCIA com os tipos do cadastro não depende do atendimento especializado: sem tipo ofertado, o processo publica")]
    public void DadoColetadoTipoDeficienciaDoCadastro_NaoDependeDoAtendimentoEspecializado()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        DadoColetado dado = DadoColetadoDeTeste.Coletando("TIPO_DEFICIENCIA", 0)
            .ComRotulo("Qual o tipo de deficiência?")
            .DoTipo(TipoDeCampo.EscolhaUnica)
            .ComClassificacao("SENSIVEL")
            .Construir();
        processo.DefinirItensNaFaseDaImportacao([dado]).IsSuccess.Should().BeTrue();

        OpcoesDoProcessoPorDado.OrigemDasOpcoes(processo.Campos.Single(static c => c.DadoCodigo == "TIPO_DEFICIENCIA")).Should().Be(OrigemValoresColeta.Catalogo);
        Result<VersaoConfiguracao> resultado = Publicar(processo);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    /// <summary>
    /// Com a condição PcD ofertada (pré-requisito da ADR-0067) e nenhum tipo de deficiência, só o dado de tipo de
    /// deficiência fica sem valor para oferecer ao candidato.
    /// </summary>
    private static DadoColetado DadoDeTipoDeDeficienciaDoProcesso() => DadoColetadoDeTeste.Coletando("TIPO_DEFICIENCIA", 0)
        .ComRotulo("Qual o tipo de deficiência?")
        .DoTipo(TipoDeCampo.EscolhaUnica)
        .ComOrigem(OrigemValoresColeta.OpcoesDoProcesso)
        .Construir();

    [Fact(DisplayName = "TIPO_DEFICIENCIA com a origem do processo, copiada antes dos tipos do cadastro, segue com as opções da oferta: sem tipo ofertado, item vermelho e Publicar recusa")]
    public void PreCanon_DadoColetadoTipoDeficienciaDaOfertaSemValoresOfertados()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        processo.DefinirAtendimentoEspecializado(OfertaComCondicaoPcd()).IsSuccess.Should().BeTrue();
        processo.DefinirItensNaFaseDaImportacao([DadoDeTipoDeDeficienciaDoProcesso()]).IsSuccess.Should().BeTrue();

        VermelhosForaDoFormulario(processo).Should().ContainSingle()
            .Which.Codigo.Should().Be("dado_coletavel_sem_valores_ofertados");

        ExigirPublicacaoRecusada(processo, "ProcessoSeletivo.DadoColetadoSemValoresOfertados");
    }

    private static DadoColetado CampoRecursoAcessibilidade() => DadoColetadoDeTeste.Coletando(AtendimentoEspecializado.DadoRecursoAcessibilidade, 0)
        .ComRotulo("De qual recurso de acessibilidade você vai precisar?")
        .DoTipo(TipoDeCampo.EscolhaMultipla)
        .ComClassificacao("SENSIVEL")
        .Construir();

    [Fact(DisplayName = "Pré-canonicalização: dado coletável RECURSO_ACESSIBILIDADE sem nenhum recurso ofertado — item vermelho e Publicar recusa com DadoColetadoSemValoresOfertados")]
    public void PreCanon_DadoColetadoRecursoAcessibilidadeSemValoresOfertados()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        processo.DefinirAtendimentoEspecializado(OfertaComCondicaoPcd()).IsSuccess.Should().BeTrue();
        processo.DefinirItensNaFaseDaImportacao([CampoRecursoAcessibilidade()]).IsSuccess.Should().BeTrue();

        VermelhosForaDoFormulario(processo).Should().ContainSingle()
            .Which.Codigo.Should().Be("dado_coletavel_sem_valores_ofertados");

        ExigirPublicacaoRecusada(processo, "ProcessoSeletivo.DadoColetadoSemValoresOfertados");
    }

    [Fact(DisplayName = "Dado coletável RECURSO_ACESSIBILIDADE oferece os recursos do atendimento especializado, pelo código, e o processo publica")]
    public void DadoColetadoRecursoAcessibilidade_OpcoesSaoOsRecursosOfertados()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        OfertarSalaDeAmamentacaoELedor(processo);
        processo.DefinirItensNaFaseDaImportacao([CampoRecursoAcessibilidade()]).IsSuccess.Should().BeTrue();

        processo.OpcoesDoProcesso(AtendimentoEspecializado.DadoRecursoAcessibilidade)
            .Select(static o => (o.Codigo, o.Rotulo, o.Ordem))
            .Should().Equal(("LEDOR", "Ledor", 0), ("SALA_AMAMENTACAO", "Sala para amamentação", 1));

        Result<VersaoConfiguracao> resultado = Publicar(processo);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact(DisplayName = "Pré-canonicalização: cursos com conjuntos diferentes de cotas da lei — item vermelho e Publicar recusa")]
    public void PreCanon_CotasDaLeiDiferentesEntreOfertas()
    {
        ProcessoSeletivo processo = ProcessoConforme([OfertaFederalCompleta(), DistribuicaoAmpla(10)]);
        processo.DefinirCascataRemanejamento(CascataCompleta()).IsSuccess.Should().BeTrue();

        SoEstesItensVermelhos(processo, "modalidade_cotas_da_lei_diferentes_entre_ofertas");

        ExigirPublicacaoRecusada(processo, ProcessoSeletivoErrorCodes.CotasDaLeiDiferentesEntreOfertas);
    }

    /// <summary>
    /// A regra copiada sem a opção pelas cotas — a linha anterior à cópia da regra — dá cota e ação
    /// afirmativa a todo candidato: os dois itens acendem, e a publicação recusa pela forma da regra,
    /// que é o que pede gravar a distribuição de novo.
    /// </summary>
    [Fact(DisplayName = "Pré-canonicalização: regras que dão cota e ação afirmativa ao mesmo candidato — item vermelho e Publicar recusa")]
    public void PreCanon_CotaEAcaoAfirmativaDerivaveisJuntas()
    {
        ProcessoSeletivo processo = ProcessoComCotaEAcaoAfirmativa(PredicadoDnf.SemClausula, PredicadoDnf.SemClausula);

        SoEstesItensVermelhos(processo, "modalidade_regra_incoerente_com_a_natureza", "derivacao_cota_e_acao_afirmativa_juntas");

        ExigirPublicacaoRecusada(processo, ProcessoSeletivoErrorCodes.RegraIncoerenteComANatureza);
    }

    /// <summary>
    /// Sobre dado de seleção múltipla, <c>IGUAL</c> é pertinência: o candidato que marca os dois
    /// valores satisfaz as duas regras, então valores diferentes não as tornam excludentes.
    /// </summary>
    [Fact(DisplayName = "Pré-canonicalização: IGUAL a valores diferentes em dado de seleção múltipla não separa cota de ação afirmativa")]
    public void PreCanon_DadoMultivalorado_NaoProvaExclusao()
    {
        ProcessoSeletivo processo = CotaEAcaoAfirmativaPor("CONDICAO_ATENDIMENTO", "A", "B");
        DadoColetado condicao = DadoColetadoDeTeste.Coletando("CONDICAO_ATENDIMENTO", 0)
            .ComRotulo("Você se enquadra em alguma condição de atendimento?")
            .DoTipo(TipoDeCampo.EscolhaMultipla)
            .Construir();
        processo.DefinirItensNaFaseDaImportacao([condicao]).IsSuccess.Should().BeTrue();

        ItemDaExclusividadeOk(processo).Should().BeFalse();
    }

    private static void OfertarSalaDeAmamentacaoELedor(ProcessoSeletivo processo)
    {
        processo.DefinirAtendimentoEspecializado(
            AtendimentoEspecializado.Criar(
                [],
                [RecursoOfertado.Criar(Guid.CreateVersion7(), "SALA_AMAMENTACAO", "Sala para amamentação"),
                 RecursoOfertado.Criar(Guid.CreateVersion7(), "LEDOR", "Ledor")],
                []).Value!).IsSuccess.Should().BeTrue();
    }

    private static ProcessoSeletivo ProcessoComReferenciaAFaseRemovida()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        FaseCronograma faseComExigencia = FaseBaseDaImportacao();
        FaseCronograma faseAncora = FaseDeHomologacao();
        TrocarCronogramaComFormularioDoRecurso(processo, [faseComExigencia, faseAncora], faseComExigencia);

        ExigirDeclaracaoDeMaioridade(processo, faseComExigencia.Id);

        ReferenciarOFimDaFase(processo, faseAncora);

        FormularioDeTeste.TrocarCronograma(processo, [faseComExigencia])
            .IsSuccess.Should().BeTrue();

        return processo;
    }

}
