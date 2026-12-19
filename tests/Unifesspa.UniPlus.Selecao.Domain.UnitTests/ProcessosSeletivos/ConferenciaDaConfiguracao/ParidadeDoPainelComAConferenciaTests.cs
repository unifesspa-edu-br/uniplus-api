namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ConferenciaDaConfiguracao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ImportacaoDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

/// <summary>
/// O painel de conformidade e a conferência da configuração julgam o mesmo processo: todos os itens do painel conformes é a
/// configuração apta, inclusive nas declarações das fases e das etapas, que têm item próprio para o que nenhum outro item cobre.
/// </summary>
public sealed class ParidadeDoPainelComAConferenciaTests
{
    public static TheoryData<string> Cenarios => ["conforme", "sem etapas", "sem nome", "sem identificador", "etapa com fase inexistente", "fase com período invertido", "etapa com período invertido"];

    [Theory(DisplayName = "O painel mostra todos os itens conformes exatamente quando a configuração está apta")]
    [MemberData(nameof(Cenarios))]
    public void Painel_TodoConforme_SeESoSeAConfiguracaoEstaApta(string cenario)
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        ConfiguracaoDeclarada configuracao = Lida(cenario, processo);
        CadastrosDaConfiguracao cadastros = CadastrosDeTeste.Para(processo);

        IReadOnlyList<ItemConformidade> itens = ChecklistDeConformidade.AvaliarConformidade(configuracao, cadastros);
        itens.Should().Contain(item => item.Codigo == "nome_do_processo_nao_declarado");
        bool painelTodoConforme = itens.All(static item => item.Ok);
        bool configuracaoApta = ConfiguracaoAptaACongelar.Conferir(processo.Id, configuracao, cadastros).IsSuccess;

        painelTodoConforme.Should().Be(configuracaoApta);
        configuracaoApta.Should().Be(cenario == "conforme");
    }

    [Fact(DisplayName = "Referência ausente no catálogo impede a conferência e aparece no painel")]
    public void ReferenciaAusente_PainelEConferenciaApontamPendencia()
    {
        ConfiguracaoDeclarada configuracao = ProcessoConformeFactory.Criar().Declaracao();
        CadastrosDaConfiguracao cadastros = CadastrosDeTeste.Padrao;

        CausasQueImpedemCongelar.De(configuracao, cadastros)
            .Should().Contain(erro => erro.Error.Code == "ProcessoSeletivo.RegraCitadaNaoCorrespondeAoCatalogo");
        ChecklistDeConformidade.AvaliarConformidade(configuracao, cadastros)
            .Should().Contain(item => item.Codigo.StartsWith("regra_citada_", StringComparison.Ordinal) && !item.Ok);
    }

    [Theory(DisplayName = "Cada item estrutural pendente do painel é uma causa de conformidade no bloco da dimensão dele, e só eles")]
    [MemberData(nameof(Cenarios))]
    public void ItemEstruturalPendente_EUmaCausaDeConformidadeNoBlocoDaDimensao(string cenario)
    {
        ConfiguracaoDeclarada configuracao = Lida(cenario, ProcessoConformeFactory.Criar());

        (string Codigo, string? Bloco)[] pendentes =
            [.. ItensEstruturaisDeConformidade.Avaliar(configuracao).Where(static item => !item.Ok).Select(static item => (item.Codigo, (string?)DimensaoConformidade.BlocoDoDocumento(item.Dimensao)))];
        (string? Origem, string? Campo)[] causas =
            [.. ChecklistDeConformidade.CausasDeConformidade(configuracao).Select(static causa => (causa.Origem, causa.Field))];

        causas.Should().Equal(pendentes.Select(static pendente => ((string?)pendente.Codigo, pendente.Bloco)));
    }

    [Theory(DisplayName = "Com defeito só num assunto, os itens do painel pendentes são exatamente os desse assunto, e os dos demais ficam conformes")]
    [MemberData(nameof(AssuntosDoPainel))]
    public void AssuntoComDefeito_PendeSoOsItensDoAssuntoNoPainel(string assunto)
    {
        CenarioDeCongelamentoPorAssunto comDefeito = CenarioDeCongelamentoPorAssunto.Para("Publicar");
        comDefeito.Quebrar(new HashSet<string> { assunto });

        comDefeito.CausasPorAssunto().Single(doAssunto => doAssunto.Assunto == assunto).Causas.Should().NotBeEmpty();
        comDefeito.CausasPorAssunto().Where(doAssunto => doAssunto.Assunto != assunto).Should().NotBeEmpty();
        comDefeito.CausasPorAssunto().Where(doAssunto => doAssunto.Assunto != assunto).Should().OnlyContain(static doAssunto => doAssunto.Causas.Count == 0);
        comDefeito.Painel().Where(static item => !item.Ok).Select(static item => item.Codigo).Should().BeEquivalentTo(ItensPendentesPorAssunto[assunto]);
        CenarioDeCongelamentoPorAssunto.Para("Publicar").Painel().Should().NotBeEmpty();
        CenarioDeCongelamentoPorAssunto.Para("Publicar").Painel().Should().OnlyContain(static item => item.Ok);
    }

    [Fact]
    public void PreenchimentoIncoerente_PainelProjetaCadaCausaNaDimensao()
    {
        CenarioDeCongelamentoPorAssunto cenario = CenarioDeCongelamentoPorAssunto.Para("Publicar");
        cenario.Quebrar(new HashSet<string> { "PreenchimentoDasVagas" });
        string[] causas = [.. cenario.CausasPorAssunto().Single(static assunto => assunto.Assunto == "PreenchimentoDasVagas")
            .Causas.Select(static causa => $"{causa.Error.Code}:{causa.Field}")];
        ItemConformidade[] itens = [.. cenario.Painel().Where(static item => item.Dimensao == DimensaoConformidade.PreenchimentoDasVagas)];
        causas.Should().NotBeEmpty();
        itens.Should().OnlyContain(static item => !item.Ok);
        itens.Select(static item => item.Codigo).Should().Equal(causas);
    }

    [Fact]
    public void SemVagasESemPreenchimento_PainelNaoIncluiItensDaDimensao()
    {
        CenarioDeCongelamentoPorAssunto cenario = CenarioDeCongelamentoPorAssunto.Para("Publicar");
        cenario.SemPreenchimento(semOfertas: true);
        cenario.Painel()
            .Should().NotContain(static item => item.Dimensao == DimensaoConformidade.PreenchimentoDasVagas);
    }

    [Fact]
    public void ComVagasESemPreenchimento_PainelEConferenciaApontamPendencia()
    {
        CenarioDeCongelamentoPorAssunto cenario = CenarioDeCongelamentoPorAssunto.Para("Publicar");
        cenario.SemPreenchimento();
        ItemConformidade item = cenario.Painel().Single(static item => item.Dimensao == DimensaoConformidade.PreenchimentoDasVagas);
        Unifesspa.UniPlus.Kernel.Results.FieldError causa = cenario.CausasPorAssunto()
            .Single(static assunto => assunto.Assunto == "PreenchimentoDasVagas").Causas.Should().ContainSingle().Subject;
        causa.Error.Code.Should().Be(PreenchimentoDasVagasErrorCodes.PreenchimentoNaoDeclarado);
        causa.Field.Should().Be("preenchimentoDasVagas");
        item.Ok.Should().BeFalse();
        item.Codigo.Should().Be($"{causa.Error.Code}:{causa.Field}");
    }

    [Fact(DisplayName = "O assunto de conformidade por item tem uma causa para cada item pendente do painel, com o mesmo código e o bloco da dimensão dele")]
    public void AssuntoDeConformidade_TemUmaCausaPorItemPendenteNoMesmoBloco()
    {
        CenarioDeCongelamentoPorAssunto comDefeito = CenarioDeCongelamentoPorAssunto.Para("Publicar");
        comDefeito.Quebrar(new HashSet<string> { "Conformidade" });

        (string Codigo, string Bloco)[] doPainel =
            [.. comDefeito.Painel().Where(static item => !item.Ok).Select(static item => (item.Codigo, DimensaoConformidade.BlocoDoDocumento(item.Dimensao)))];
        (string? Origem, string? Campo)[] dasCausas =
            [.. comDefeito.CausasPorAssunto().Single(static doAssunto => doAssunto.Assunto == "Conformidade").Causas.Select(static causa => (causa.Origem, causa.Field))];

        doPainel.Should().NotBeEmpty();
        dasCausas.Should().Equal(doPainel.Select(static item => ((string?)item.Codigo, (string?)item.Bloco)));
    }

    [Fact(DisplayName = "No processo de resultado importado com a importação por completar, só o item da importação pende no painel e só o assunto da importação tem causa")]
    public void ImportacaoPorCompletar_PendeSoOItemEOAssuntoDaImportacao()
    {
        ProcessoSeletivo processo = ProcessoDaImportacaoDeTeste.ImportadoConforme();
        processo.RemoverFormulario(PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();
        processo.DefinirImportacaoDoResultado(ProcessoDaImportacaoDeTeste.UmRelatorio, null).IsSuccess.Should().BeTrue();
        CadastrosDaConfiguracao cadastros = CadastrosDeTeste.Para(processo);
        ContextoDaConferencia contexto = ContextoDaConferencia.De(processo.Declaracao(), cadastros);

        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), cadastros).Where(static item => !item.Ok).Select(static item => item.Codigo)
            .Should().Equal("importacao_do_resultado");
        CausasQueImpedemCongelar.Assuntos.Where(assunto => assunto.Causas(contexto).Any()).Select(static assunto => assunto.Nome)
            .Should().Equal(NomeDoAssunto.ImportacaoDoResultado);
    }

    [Theory]
    [InlineData(null, null, false, false)]
    [InlineData("RECURSO", null, false, false)]
    [InlineData("RECURSO", false, false, false)]
    [InlineData("RECURSO", true, true, false)]
    [InlineData("RECURSO", false, true, false)]
    [InlineData("RECURSO", true, false, true)]
    public void FormularioDoRecurso_PainelEConferenciaConcordam(string? codigo, bool? mesmaFase, bool obrigatorio, bool conforme)
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.Configuracao(codigo, mesmaFase, obrigatorio);
        VerificarParidadeDoFormulario(configuracao, conforme);
    }

    [Theory]
    [InlineData(null, null, false, false)]
    [InlineData("RECURSO", null, false, false)]
    [InlineData("RECURSO", false, false, false)]
    [InlineData("RECURSO", true, true, false)]
    [InlineData("RECURSO", false, true, false)]
    [InlineData("RECURSO", true, false, true)]
    public void FormularioDoRecursoDaEtapa_PainelEConferenciaConcordam(string? codigo, bool? mesmaFase, bool obrigatorio, bool conforme)
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.ComEtapa(codigo, mesmaFase, obrigatorio);
        VerificarParidadeDoFormulario(configuracao, conforme);
    }

    private static void VerificarParidadeDoFormulario(ConfiguracaoDeclarada configuracao, bool conforme)
    {
        ContextoDaConferencia contexto = ContextoDaConferencia.De(configuracao, CadastrosDeTeste.Padrao);
        bool item = ChecklistDeConformidade.AvaliarConformidade(configuracao, CadastrosDeTeste.Padrao)
            .Single(static i => i.Codigo == "cronograma_formulario_do_recurso").Ok;
        bool causa = CausasQueImpedemCongelar.Assuntos.Single(static a => a.Nome == NomeDoAssunto.Recursos)
            .Causas(contexto).Any(static c => c.Error.Code.StartsWith("uniplus.selecao.formulario_do_recurso.", StringComparison.Ordinal));
        item.Should().Be(conforme);
        causa.Should().Be(!conforme);
    }

    [Fact(DisplayName = "O catálogo de itens pendentes por assunto cobre exatamente os assuntos da conferência que o cenário de inscrição própria quebra")]
    public void ItensPendentesPorAssunto_CobremOsAssuntosDaConferencia() =>
        ItensPendentesPorAssunto.Keys.Should().BeEquivalentTo(
            CausasQueImpedemCongelar.Assuntos.Select(static assunto => assunto.Nome).Except(CenarioDeCongelamentoPorAssunto.AssuntosSoDoResultadoImportado));

    public static TheoryData<string> AssuntosDoPainel => [.. ItensPendentesPorAssunto.Keys];

    private static readonly Dictionary<string, string[]> ItensPendentesPorAssunto = new(StringComparer.Ordinal)
    {
        ["Identificacao"] = ["nome_do_processo_nao_declarado", "identificador_legivel_nao_declarado", "localidade_nao_declarada", "algoritmo_contagem_prazo_nao_declarado", "calendario_vigente_ausente"],
        ["Conformidade"] = ["taxa_inscricao_nao_declarada"],
        ["Declaracoes"] = ["cronograma_fases_declaradas"],
        ["ReferenciasDeRegra"] = ["regra_citada_classificacao.regraCalculo"],
        ["Conjunto"] = ["etapas_em_conjunto"],
        ["Completude"] = ["cronograma_fase_agrupadora_sem_etapa_pontuada", "cronograma_etapa_declara_a_fase"],
        ["Recursos"] = ["cronograma_procedimento_de_recurso"],
        ["Bancas"] = ["cronograma_recurso_com_banca_que_julga"],
        ["CorrecaoIndependente"] = ["etapa_correcao_independente_com_dois_corretores"],
        ["TiposDeAto"] = ["cronograma_resultado_declarado_com_papel", "cronograma_tipo_que_congela_nao_eh_resultado", "cronograma_tipo_de_ato_unico_declarado_uma_vez"],
        ["PreenchimentoDasVagas"] = ["uniplus.selecao.preenchimento_das_vagas.modalidade_nao_ofertada:preenchimentoDasVagas.ordemDeOcupacao[1]", "uniplus.selecao.preenchimento_das_vagas.modalidade_nao_ofertada:preenchimentoDasVagas.quadroDeRemanejamento[1].modalidadeCodigo"],
        ["ConsequenciasDoDescumprimento"] = ["exigencia_acrescimo_nao_oferecido"],
        ["CondicoesParaRegistrarConfiguracao"] = ["exigencia_condicional_vazia_determina_resultado"],
        ["MotivosDeDecisao"] = ["motivos_escolhidos_ativos_no_cadastro", "motivos_escolhidos_de_tipo_declarado_pelo_lugar"],
        ["ProvaPresencial"] = ["prova_presencial"],
        ["Assinantes"] = ["Assinantes.Repetido:fases[0].assinantes[1]"],
    };

    private static readonly DateTimeOffset Inicio = new(2026, 3, 2, 12, 0, 0, TimeSpan.Zero);

    private static readonly Dictionary<string, Func<ConfiguracaoLidaBuilder, ConfiguracaoLidaBuilder>> Defeitos = new(StringComparer.Ordinal)
    {
        ["conforme"] = static lida => lida,
        ["sem etapas"] = static lida => lida.SemEtapas(),
        ["sem nome"] = static lida => lida.SemNome(),
        ["sem identificador"] = static lida => lida.SemIdentificador(),
        ["etapa com fase inexistente"] = static lida => lida.ComEtapa(ApoioDeEtapaReidratada.DeProvaObjetiva(Guid.CreateVersion7(), "Prova", 99, "FASE_INEXISTENTE", 1m)),
        ["fase com período invertido"] = static lida => lida.ComFase(FaseComPeriodoInvertido()),
        ["etapa com período invertido"] = static lida => lida.SemEtapas().ComEtapa(EtapaComPeriodoInvertido()),
    };

    private static FaseCronograma FaseComPeriodoInvertido() =>
        FaseReidratadaBuilder.De(new ModeloDeFase("FASE_DO_PERIODO", 99).Criar()).ComPeriodo(Inicio, Inicio.AddDays(-1)).Montar();

    private static EtapaProcesso EtapaComPeriodoInvertido() =>
        new ModeloDeEtapa("Prova") { FaseCodigo = "RESULTADO_FINAL", Inicio = Inicio, Fim = Inicio.AddDays(-1) }.Adotada();

    private static ConfiguracaoDeclarada Lida(string cenario, ProcessoSeletivo processo) => Defeitos[cenario](ConfiguracaoLidaBuilder.Do(processo)).Montar();
}
