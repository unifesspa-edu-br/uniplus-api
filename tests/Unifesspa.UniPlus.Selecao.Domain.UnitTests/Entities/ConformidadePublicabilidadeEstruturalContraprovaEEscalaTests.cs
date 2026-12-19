namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Desempate;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioConformidadePublicabilidadeEstrutural;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoEnemComCalculoLocal;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosDocumentosExigidosDoProcessoSeletivo;

public sealed class ConformidadePublicabilidadeEstruturalContraprovaEEscalaTests
{
    [Fact(DisplayName = "Contraprova: dado coletável CONDICAO_ATENDIMENTO com condição ofertada mantém o item Ok")]
    public void Contraprova_DadoColetadoCondicaoAtendimentoComOferta_ChecklistVerde()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        processo.DefinirAtendimentoEspecializado(OfertaComCondicaoPcd()).IsSuccess.Should().BeTrue();
        DadoColetado dado = DadoColetadoDeTeste.Coletando("CONDICAO_ATENDIMENTO", 0)
            .ComRotulo("Você se enquadra em alguma condição de atendimento?")
            .DoTipo(TipoDeCampo.EscolhaMultipla)
            .Construir();
        processo.DefinirItensNaFaseDaImportacao([dado]).IsSuccess.Should().BeTrue();

        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo)).Should().Contain(
            i => i.Codigo == "dado_coletavel_sem_valores_ofertados" && i.Ok);

        Result<VersaoConfiguracao> resultado = Publicar(processo);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact(DisplayName = "Contraprova: dado coletável com tipo de campo Booleano não aciona a conferência, mesmo sem oferta correspondente")]
    public void Contraprova_DadoColetadoBooleano_NaoAcionaAConferencia()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        // Mesmo código de dado da conferência, mas TipoDeCampo fora de {SelecaoUnica, SelecaoMultipla}
        // — a conferência só se aplica a campo com opções, que é o que fica vazio sem oferta.
        DadoColetado dado = DadoColetadoDeTeste.Coletando("CONDICAO_ATENDIMENTO", 0).ComRotulo("Possui alguma condição de atendimento?").Construir();
        processo.DefinirItensNaFaseDaImportacao([dado]).IsSuccess.Should().BeTrue();

        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo)).Should().Contain(
            i => i.Codigo == "dado_coletavel_sem_valores_ofertados" && i.Ok);

        Result<VersaoConfiguracao> resultado = Publicar(processo);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    private static readonly string[] ItensDeReferenciaTemporal =
    [
        "referencia_temporal_ausente_com_gatilho_etario",
        "referencia_temporal_fase_fora_do_cronograma",
        "referencia_temporal_extremo_da_fase_ausente",
        "referencia_temporal_fim_inscricao_indisponivel",
    ];

    // Exigência GERAL, sem qualquer condição de gatilho — não aciona FAIXA_ETARIA.
    private static RegraDeComprovacao ExigenciaGeralDeIdentidade(Guid faseId) => RegraDeComprovacao.CriarRegraDeDocumento(
        new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "IDENTIDADE", "Documento de identidade", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(faseId, null, FormularioDeTeste.FormularioDaInscricao))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []))
            .ComIndeferimento(new IndeferimentoDoDocumento(true, null, [BaseLegalResolvida()]))
            .ComRequisitos(new RequisitosDoDocumento(FormatosPermitidos.Criar(true, null).Value!, null, new PrazoDeEmissaoBuilder().SemPrazo().Construir(), new ValidadeDoDocumentoBuilder().NaoExige().Construir()))
            .ComDados(null)
            .Criar().Value!,
        0).Value!;

    [Fact(DisplayName = "Contraprova: ausência de gatilho por FAIXA_ETARIA mantém os quatro itens de referência temporal Ok, mesmo com outras exigências configuradas")]
    public void Contraprova_SemGatilhoPorFaixaEtaria_ChecklistVerde()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        processo.DefinirDocumentosExigidosNosFormulariosMinimos([ExigenciaGeralDeIdentidade(processo.CronogramaFases.Single(static f => !f.ColetaInscricao).Id)])
            .IsSuccess.Should().BeTrue();

        IReadOnlyList<ItemConformidade> checklist = ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo));
        foreach (string item in ItensDeReferenciaTemporal)
        {
            checklist.Should().Contain(i => i.Codigo == item && i.Ok, $"sem gatilho por FAIXA_ETARIA — \"{item}\" não pode ficar vermelho");
        }

        Result<VersaoConfiguracao> resultado = Publicar(processo);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    // ══════════════════════════════════════════════════════════════════════════════════════
    // Conferências que a raiz aplica antes do agregador — localidade e convenção de contagem
    // ══════════════════════════════════════════════════════════════════════════════════════

    private static FaseCronograma FaseFinal(int ordem, string codigo = "RESULTADO_FINAL") => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), codigo, OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false,
            coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(ordem, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(
            Produtos: [ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Definitivo)],
            RegraRecurso: null),
        bancasRequeridas: []).Value!;

    [Fact(DisplayName = "Convenção de contagem não declarada com fase que aceita recurso — item vermelho e Publicar recusa com AlgoritmoContagemPrazoNaoDeclarado")]
    public void ContagemDePrazos_AlgoritmoNaoDeclarado()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(processo).SemAlgoritmoDeContagem().Montar();

        AfirmarRecusaDaConfiguracaoLida(processo, lida, "ProcessoSeletivo.AlgoritmoContagemPrazoNaoDeclarado", "algoritmo_contagem_prazo_nao_declarado");
    }

    [Fact(DisplayName = "Localidade ausente — item vermelho e Publicar recusa com LocalidadeAusente")]
    public void ContagemDePrazos_LocalidadeAusente()
    {
        ProcessoSeletivo processo = ProcessoConforme();

        // A localidade é exigida desde a criação, então o fluxo público não alcança este estado: o documento lido, que não passa
        // pela criação, é que pode entregar a configuração sem ela.
        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(processo).SemLocalidade().Montar();

        AfirmarRecusaDaConfiguracaoLida(processo, lida, "ProcessoSeletivo.LocalidadeAusente", "localidade_nao_declarada");
    }

    private static CadastrosDaConfiguracao CadastrosDoProcesso(ProcessoSeletivo processo) =>
        CadastrosDeTeste.Com(ContagemDePrazosDeTeste.ComCalendarioVigente, motivosEscolhidos: MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo)).ComRegrasDo(processo);

    private static Result<VersaoConfiguracao> PublicarConfiguracaoLida(ProcessoSeletivo processo, ConfiguracaoDeclarada lida, CadastrosDaConfiguracao cadastros) =>
        processo.Publicar(
            new CenarioDeCongelamento { Dados = Dados(), Documento = new DocumentoCongelado("{}"u8.ToArray(), "1.1", "canonical-json/sha256@v1", HashFixo), AtorUsuarioContaId = "teste" }, lida, cadastros);

    private static void AfirmarRecusaDaConfiguracaoLida(ProcessoSeletivo processo, ConfiguracaoDeclarada lida, string codigoDaRecusa, params string[] itensVermelhos)
    {
        CadastrosDaConfiguracao cadastros = CadastrosDoProcesso(processo);

        ChecklistDeConformidade.AvaliarConformidade(lida, cadastros).Where(static i => !i.Ok).Select(static i => i.Codigo)
            .Should().Equal(itensVermelhos);
        Result<VersaoConfiguracao> resultado = PublicarConfiguracaoLida(processo, lida, cadastros);
        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(codigoDaRecusa);
    }

    private static FaseCronograma FasePreliminarDeGabaritoSemDefinitivo() => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "RESULTADO_PRELIMINAR", OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false,
            coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(
            2, Inicio: null, Fim: new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(
            Produtos: [ProdutoDaFase.Criar("GABARITO", PapelDaPublicacaoPrevista.Preliminar)], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    [Fact(DisplayName = "Fase que publica o preliminar de um tipo de ato sem o definitivo do mesmo tipo — item vermelho e Publicar recusa")]
    public void FechamentoDoCiclo_PreliminarSemDefinitivoDoMesmoTipo_ReprovaNoChecklistENaPublicacao()
    {
        ProcessoSeletivo processo = ProcessoConforme();

        // O fechamento do ciclo é conferido só na publicação: a gravação do cronograma aceita a fase com preliminar sem definitivo.
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, FasePreliminarDeGabaritoSemDefinitivo(), FaseFinal(3, "CONCLUSAO_DO_CICLO")], [], new([]))
            .IsSuccess.Should().BeTrue();

        SoEstesItensVermelhos(processo, "cronograma_conclusao_do_ciclo_recursal");

        ExigirPublicacaoRecusada(processo, "ProcessoSeletivo.FaseComPreliminarSemDefinitivo");
    }

    // Duas pendências ao mesmo tempo, de conferências que Publicar() avalia em ordem conhecida: a convenção de contagem (2º) e a
    // taxa de inscrição, que é item estrutural e cai no agregador genérico (3º). Quem lê o checklist de cima para baixo
    // tem de encontrar a causa que efetivamente bloqueia antes da que só apareceria depois dela.
    private static ProcessoSeletivo ProcessoComTaxaPendente()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        processo.DefinirTaxaInscricao(null!);
        DeclaracoesObrigatoriasDeTeste.Declarar(processo);

        return processo;
    }

    [Fact(DisplayName = "Com duas pendências simultâneas, o checklist lista a que bloqueia a publicação antes da outra")]
    public void ContagemDePrazos_PrecedenciaDoChecklistSegueAsConferencias()
    {
        ProcessoSeletivo processo = ProcessoComTaxaPendente();
        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(processo).SemAlgoritmoDeContagem().Montar();
        CadastrosDaConfiguracao cadastros = CadastrosDoProcesso(processo);

        string[] vermelhos = [.. ChecklistDeConformidade.AvaliarConformidade(lida, cadastros).Where(static i => !i.Ok).Select(static i => i.Codigo)];

        // Equal, não BeEquivalentTo: aqui a ORDEM é o que está sendo provado.
        vermelhos.Should().Equal(
            ["algoritmo_contagem_prazo_nao_declarado", "taxa_inscricao_nao_declarada"],
            "a convenção de contagem é conferência anterior ao agregador de itens estruturais, e o " +
            "checklist reproduz a precedência de Publicar()");

        PublicarConfiguracaoLida(processo, lida, cadastros).Error!.Code.Should().Be(
            "ProcessoSeletivo.AlgoritmoContagemPrazoNaoDeclarado", "a publicação recusa pela primeira causa da mesma precedência");
    }

    [Fact(DisplayName = "Contraprova: sem fase que aceite recurso, a convenção de contagem não é exigida")]
    public void ContagemDePrazos_SemRecursoNaoExigeConvencao()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: ProcessoConformeFactory.FaseSemRecurso());
        processo.CronogramaFases.Should().OnlyContain(static fase => fase.RegraRecurso == null);
        processo.Etapas.Should().OnlyContain(static etapa => etapa.Recursos.Count == 0);
        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(processo).SemAlgoritmoDeContagem().Montar();
        lida.Cronograma.AlgoritmoContagemPrazo.Should().BeNull();
        CadastrosDaConfiguracao cadastros = CadastrosDoProcesso(processo);

        ChecklistDeConformidade.AvaliarConformidade(lida, cadastros).Should().OnlyContain(static item => item.Ok);
        Result<VersaoConfiguracao> resultado = PublicarConfiguracaoLida(processo, lida, cadastros);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    // ══════════════════════════════════════════════════════════════════════════════════════
    // Processo baseado em ENEM com cálculo local: resolução, quadro e grupo das ofertas
    // ══════════════════════════════════════════════════════════════════════════════════════

    [Fact(DisplayName = "ENEM com cálculo local: resolução, quadro e grupo do quadro em toda oferta — os itens existem, nenhum vermelho, e Publicar conclui")]
    public void Enem_ProcessoCompletoPublica()
    {
        ProcessoSeletivo processo = ProcessoEnemLocal([OfertaAmpla(10, GrupoTecnologica), OfertaAmpla(5, GrupoHumanisticaI)]);

        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo)).Select(static i => i.Codigo).Should().Contain(
            ["classificacao_resolucao_peso_area_enem_ausente", "distribuicao_vagas_oferta_sem_grupo_area_enem", "classificacao_grupo_area_enem_da_oferta_fora_do_quadro", "desempate_area_enem_sem_quadro"],
            "a exigência existe, e o item existe com ela; o do desempate sem quadro some só quando a resolução está pendente");
        SoEstesItensVermelhos(processo);

        Result<VersaoConfiguracao> resultado = Publicar(processo);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact(DisplayName = "Escala da nota final: ENEM com banca separada de importação e etapa própria publica quando a classificação declara a escala")]
    public void EscalaDaNotaFinal_EnemComEtapaPropria_Publica()
    {
        ProcessoSeletivo processo = ProcessoEnemLocal([OfertaAmpla(10, GrupoTecnologica)]);
        EtapaProcesso notaDoEnem = EtapaDaNotaDoEnem();
        notaDoEnem.DefinirBancas([BancasDeTeste.DaEtapa(TipoDeBanca.ImportacaoDasNotasDoInep)]);
        processo.DefinirEtapas(
            [
                notaDoEnem,
                EtapaDeProvaObjetiva("Entrevista", CaraterEtapa.Classificatoria, 2, 1m, null, "RESULTADO_FINAL"),
            ], new(notaDoEnem.Bancas.Select(static banca => new ConferenciaDaBancaDeclarada(
                banca.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.CreateVersion7())], [])))).IsSuccess.Should().BeTrue();

        SoEstesItensVermelhos(processo);

        Result<VersaoConfiguracao> resultado = Publicar(processo);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact(DisplayName = "ENEM com etapa própria e só a banca de homologação não publica")]
    public void Enem_SoComBancaDeHomologacao_NaoPublica()
    {
        ProcessoSeletivo processo = ProcessoEnemLocal([OfertaAmpla(10, GrupoTecnologica)]);
        EtapaProcesso notaDoEnem = EtapaDaNotaDoEnem();
        processo.DefinirEtapas(
            [notaDoEnem, EtapaDeProvaObjetiva("Entrevista", CaraterEtapa.Classificatoria, 2, 1m, null, "RESULTADO_FINAL")], new([]))
            .IsSuccess.Should().BeTrue();

        SoEstesItensVermelhos(processo, "cronograma_banca_da_consulta_ao_inep_definida");
        Result<VersaoConfiguracao> resultado = Publicar(processo);
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NotaDoEnemSemBancaDeImportacao");
    }

    /// <summary>Cria a etapa da nota do ENEM sem declarar banca de importação separada.</summary>
    private static EtapaProcesso EtapaDaNotaDoEnem()
    {
        EtapaProcesso notaDoEnem = EtapaProcesso.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("etapa").Value!,
            new IdentificacaoDaEtapa(Nome: "Nota do ENEM", Carater: CaraterEtapa.Classificatoria, TipoEtapa: TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "NOTA_ENEM", "Nota do ENEM", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: true, exigeCorrecaoIndependente: false).Value!, Ordem: 1, FaseCodigo: "RESULTADO_FINAL"),
            new DeclaracaoDaAvaliacaoDaEtapa(Peso: 2m, NotaMinima: null, NotaMaxima: null, PassoDoLancamento: null, FormaDeAvaliacao: null, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;
        notaDoEnem.DefinirCondicaoDoPublico(ExibicaoDeTeste.Quando("MODALIDADE", Operador.Igual, "AC"));
        return notaDoEnem;
    }

    private static ConfiguracaoClassificacao ClassificacaoLocalSemEscala() => ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
    {
        RegraCalculo = Regra(RegraDeCalculoDaNota.MediaPonderada.Codigo(), 'a'),
        RegraArredondamento = Regra(RegraDeArredondamentoDaNota.Truncar.Codigo(), 'b'),
        CasasArredondamento = 2,
        RegraOrdemAlocacao = Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), 'c'),
        BaseadoEmEnem = true,
        ResolucaoPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Resolucao,
        QuadroPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Completo(),
    }).Value!;

    [Fact(DisplayName = "Escala da nota final: cálculo local sem a escala — só o item da escala fica vermelho, e Publicar recusa")]
    public void EscalaDaNotaFinal_CalculoLocalSemEscala_Recusa()
    {
        ProcessoSeletivo processo = ProcessoEnemLocal([OfertaAmpla(10, GrupoTecnologica)]);
        processo.DefinirClassificacao(ClassificacaoLocalSemEscala())
            .IsSuccess.Should().BeTrue("o rascunho aceita a classificação sem a escala");

        SoEstesItensVermelhos(processo, "classificacao_escala_nota_final_nao_declarada");
        Item(processo, "classificacao_escala_nota_final_nao_declarada").Dimensao.Should().Be(DimensaoConformidade.Classificacao);

        Result<VersaoConfiguracao> resultado = Publicar(processo);
        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.ConformidadeInsuficiente");
        resultado.Error.Message.Should().Contain("Escala da nota final");
    }

    [Fact(DisplayName = "Escala da nota final: classificação importada não tem o item, porque o resultado vem pronto de fora")]
    public void EscalaDaNotaFinal_ClassificacaoImportada_SemItem()
    {
        ProcessoSeletivo processo = ProcessoConforme();

        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Select(static i => i.Codigo).Should().NotContain("classificacao_escala_nota_final_nao_declarada");
    }
}
