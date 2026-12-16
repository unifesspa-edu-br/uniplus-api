namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static DeclaracoesAdotadasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

public sealed class ParteRecusadaPorInteiraNoCicloETiposDeAtoTests
{
    private static readonly string[] SequenciaEsperada =
    [
        "cronograma_fases_ausente",
        "cronograma_fases_declaradas",
        "cronograma_fases_em_conjunto",
        "etapas_declaradas",
        "etapas_em_conjunto",
        "cronograma_fase_agrupadora_sem_etapa_pontuada",
        "cronograma_etapa_declara_a_fase",
        "cronograma_inscricao_propria_sem_fase_de_coleta",
        "cronograma_homologacao_das_inscricoes_exigida",
        "cronograma_homologacao_das_inscricoes_com_ciclo_recursal",
        "cronograma_homologacao_das_inscricoes_com_confirmacao_do_inep",
        "cronograma_fase_que_coleta_inscricao_sem_janela",
        "cronograma_fase_sem_unidade_responsavel",
        "cronograma_fase_sem_definitivo_sem_data_final",
        "cronograma_janela_de_isencao",
        "cronograma_vagas_sem_fase_que_produz_resultado",
        "cronograma_precedencia_entre_fases",
        "cronograma_conclusao_do_ciclo_recursal",
        "cronograma_ancora_do_recurso",
        "cronograma_ancora_do_recurso_da_etapa",
        "cronograma_candidatos_atendidos_das_bancas",
        "cronograma_procedimento_de_recurso",
        "cronograma_formulario_do_recurso",
        "cronograma_banca_de_recursos_sem_candidatos_atendidos",
        "cronograma_recurso_com_banca_que_julga",
        "cronograma_instancia_superior_admitida_pelo_tipo_de_banca",
        "cronograma_instancia_superior_com_banca_da_segunda_instancia",
        "cronograma_banca_da_segunda_instancia_com_recurso_para_julgar",
        "cronograma_uma_banca_da_segunda_instancia_por_fase_ou_etapa",
        "cronograma_tipo_de_banca_com_o_minimo_de_bancas",
        "cronograma_homologacao_das_inscricoes_com_banca",
        "cronograma_importacao_externa_com_banca_de_importacao_de_candidatos",
        "cronograma_banca_com_regra_de_deliberacao",
        "cronograma_banca_com_o_minimo_de_integrantes",
        "etapa_correcao_independente_com_dois_corretores",
        "cronograma_etapa_fora_da_janela_da_fase",
        "cronograma_tipo_de_ato_com_versao_vigente",
        "cronograma_resultado_declarado_com_papel",
        "cronograma_tipo_que_congela_nao_eh_resultado",
        "cronograma_tipo_de_ato_unico_declarado_uma_vez",
    ];

    private const string MensagemDoCiclo = "Cronograma: a fase ou a etapa que publica resultado preliminar publica, nela mesma, o definitivo do mesmo tipo de ato";
    private static readonly TiposDeAtoUnicosPorObjeto Catalogo = TiposDeAtoUnicosPorObjeto.ParaChecklist(
        new Dictionary<string, string> { [AtoDoResultado] = "Resultado" }, [],
        new Dictionary<string, ClassificacaoDoTipoDeAto> { [AtoDoResultado] = new(false, false) });

    [Fact]
    public void Ciclo_FaseRecusadaNaLeitura_CitaPosicao()
    {
        ItemConformidade item = Ciclo(CronogramaComFaseRecusada(), new([]));
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: fase na posição 3 da lista de fases do documento)");
    }

    [Fact]
    public void Ciclo_EtapaRecusadaNaLeitura_CitaNome()
    {
        ItemConformidade item = Ciclo(new([]), EtapasComRecusada());
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(etapas com declaração recusada: \"Prova objetiva de exemplo\")");
    }

    [Fact]
    public void Ciclo_ListaDeFasesRecusada_CitaLista()
    {
        CronogramaDoProcesso cronograma = new([]) { FasesRecusadasPelaLeitura = [FaseOuEtapaCitada.ListaDeFasesRecusada()] };
        ItemConformidade item = Ciclo(cronograma, new([]));
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: lista de fases do documento)");
    }

    [Fact]
    public void Ciclo_SemRecusaInteira_MantemTextoEDecisao()
    {
        CronogramaDoProcesso aberto = new([(new ModeloDeFase("RESULTADO", 1).Publicando(ModeloDeFase.Preliminar("RESULTADO"))).Declarar()]);
        Ciclo(new([]), new([])).Should().Match<ItemConformidade>(item => item.Ok && item.Mensagem == MensagemDoCiclo);
        Ciclo(aberto, new([])).Should().Match<ItemConformidade>(item => !item.Ok && item.Mensagem == MensagemDoCiclo);
        CicloRecursalDoProcesso.Conferir(aberto, new([]), NomesDosTiposDeAtoDeTeste.Nenhum).Should().ContainSingle();
    }

    [Fact]
    public void Ciclo_ProdutosRecusadosEmFaseAceita_ContinuaPendenteSemRecusaInteira()
    {
        FaseCronograma fase = new ModeloDeFase("RESULTADO", 1).Adotada();
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do([fase], ComPartesRecusadas("fases[0].produtos"));
        Ciclo(cronograma, new([])).Ok.Should().BeFalse();
        cronograma.FasesRecusadasPelaLeitura.Should().BeEmpty();
    }

    [Fact]
    public void Ciclo_ParteNaoRelacionadaRecusadaNasAceitas_NaoContaComoRecusaInteira()
    {
        FaseCronograma fase = new ModeloDeFase("RESULTADO", 1).Adotada();
        EtapaProcesso etapa = new ModeloDeEtapa("Prova").Adotada();
        OrigemNoDocumento origem = ComPartesRecusadas("fases[0].bancasRequeridas", "etapas[0].bancas");
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do([fase], origem);
        EtapasDoProcesso etapas = EtapasDoProcesso.Das([etapa], origem);
        Ciclo(cronograma, etapas).Should().Match<ItemConformidade>(item => item.Ok && item.Mensagem == MensagemDoCiclo);
    }

    [Fact]
    public void Ciclo_FaseAceitaComPreliminarEFaseRecusada_PreservaCausa()
    {
        FaseDeclarada fase = new ModeloDeFase("RESULTADO", 1).Publicando(ModeloDeFase.Preliminar("RESULTADO")).Declarar();
        CronogramaDoProcesso cronograma = new([fase]) { FasesRecusadasPelaLeitura = [FaseOuEtapaCitada.DaFase("Fase recusada")] };
        CicloRecursalDoProcesso.Conferir(cronograma, new([]), NomesDosTiposDeAtoDeTeste.Nenhum)
            .Select(static causa => causa.Error.Code).Should().Equal("ProcessoSeletivo.FaseComPreliminarSemDefinitivo");
        Ciclo(cronograma, new([])).Mensagem.Should().EndWith("(fases com declaração recusada: \"Fase recusada\")");
    }

    [Theory]
    [InlineData("cronograma_tipo_de_ato_com_versao_vigente")]
    [InlineData("cronograma_resultado_declarado_com_papel")]
    [InlineData("cronograma_tipo_que_congela_nao_eh_resultado")]
    [InlineData("cronograma_tipo_de_ato_unico_declarado_uma_vez")]
    public void TiposDeAto_FaseRecusada_CadaItemCitaPosicao(string codigo)
    {
        ItemConformidade item = Tipo(codigo, CronogramaComFaseRecusada(), new([]));
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: fase na posição 3 da lista de fases do documento)");
    }

    [Theory]
    [InlineData("cronograma_tipo_de_ato_com_versao_vigente")]
    [InlineData("cronograma_resultado_declarado_com_papel")]
    [InlineData("cronograma_tipo_que_congela_nao_eh_resultado")]
    [InlineData("cronograma_tipo_de_ato_unico_declarado_uma_vez")]
    public void TiposDeAto_EtapaRecusada_CadaItemCitaNome(string codigo)
    {
        ItemConformidade item = Tipo(codigo, new([]), EtapasComRecusada());
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(etapas com declaração recusada: \"Prova objetiva de exemplo\")");
    }

    [Fact]
    public void TiposDeAto_SemRecusaInteira_MantemDecisoesETextos()
    {
        IReadOnlyList<ItemConformidade> itens = ConferenciaDosTiposDeAto.Itens(new([]), new([]), Catalogo);
        itens.Should().OnlyContain(static item => item.Ok && !item.Mensagem.Contains("com declaração recusada", StringComparison.Ordinal));
        itens.Select(static item => item.Mensagem).Should().Equal(
            "Cronograma: cada tipo de ato declarado tem versão vigente",
            "Cronograma: o tipo de ato classificado como resultado declara papel preliminar ou definitivo",
            "Cronograma: o tipo de ato que congela a configuração não é declarado como item de resultado",
            "Cronograma: o tipo de ato que só sai uma vez por processo é declarado em um único produto");
    }

    [Fact]
    public void TiposDeAto_ParteRecusadaNasAceitas_NaoContaComoRecusaInteira()
    {
        FaseCronograma fase = new ModeloDeFase("RESULTADO", 1).Adotada();
        EtapaProcesso etapa = new ModeloDeEtapa("Prova").Adotada();
        OrigemNoDocumento origem = ComPartesRecusadas("fases[0].produtos", "etapas[0].produtos");
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do([fase], origem);
        EtapasDoProcesso etapas = EtapasDoProcesso.Das([etapa], origem);
        ConferenciaDosTiposDeAto.Itens(cronograma, etapas, Catalogo)
            .Should().OnlyContain(static item => item.Ok && !item.Mensagem.Contains("com declaração recusada", StringComparison.Ordinal));
    }

    [Fact]
    public void TipoUnico_RepetidoNaFaseRecusada_FicaPendenteSemAdotarProduto()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Identificacao(),
            Fase(0, "aceita").Publicando(Definitivo(0, AtoDoResultado)),
            Fase(1, "recusada", "INEXISTENTE").Publicando(Definitivo(0, AtoDoResultado)));
        CronogramaDoProcesso cronograma = Cronograma(lidos);
        ConferenciaDosTiposDeAto.ConferirTiposUnicosRepetidos(cronograma, new([]), Catalogo).Should().BeEmpty();
        ItemConformidade item = Tipo("cronograma_tipo_de_ato_unico_declarado_uma_vez", cronograma, new([]));
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: fase na posição 2 da lista de fases do documento)");
    }

    [Fact]
    public void Painel_FaseRecusada_MantemSequenciaDosCodigos()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Identificacao(), Fase(0, "primeira"), Fase(1, "segunda", "RECURSO"), Fase(2, "terceira", "INEXISTENTE"));
        ItensDoCronograma.Avaliar(Configuracao(lidos), CadastrosDeTeste.Padrao).Select(static item => item.Codigo).Should().Equal(SequenciaEsperada);
    }

    private static CronogramaDoProcesso CronogramaComFaseRecusada() => Cronograma(
        Ler(Identificacao(), Fase(0, "primeira"), Fase(1, "segunda", "RECURSO"), Fase(2, "terceira", "INEXISTENTE")));

    private static EtapasDoProcesso EtapasComRecusada()
    {
        EtapasLidas lidas = Ler(Etapa(0, "primeira"), Etapa(1, "segunda"), Etapa(2, "terceira", tipo: "INEXISTENTE"));
        return EtapasDoProcesso.Das(lidas.Etapas, Origem(lidas));
    }

    private static ItemConformidade Ciclo(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
        CicloRecursalDoProcesso.Item(cronograma, etapas, NomesDosTiposDeAtoDeTeste.Nenhum);

    private static ItemConformidade Tipo(string codigo, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
        ConferenciaDosTiposDeAto.Itens(cronograma, etapas, Catalogo).Single(item => item.Codigo == codigo);
}
