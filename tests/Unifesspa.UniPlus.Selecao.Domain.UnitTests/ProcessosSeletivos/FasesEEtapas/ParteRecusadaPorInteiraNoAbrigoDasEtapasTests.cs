namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static DeclaracoesAdotadasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

public sealed class ParteRecusadaPorInteiraNoAbrigoDasEtapasTests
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

    [Fact]
    public void FaseDeclarada_EtapaRecusada_CitaEtapa()
    {
        ItemConformidade item = EtapasNoCronograma.ItemDaFaseDeclaradaPelaEtapa(Cronograma(), EtapasComRecusada());

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(etapas com declaração recusada: \"Prova objetiva de exemplo\")");
    }

    [Fact]
    public void Janela_EtapaDatadaPodeUsarFaseRecusada_CitaFase()
    {
        ItemConformidade item = EtapasNoCronograma.ItemDaJanelaDaEtapaNaFase(Cronograma(true), Etapas("AUSENTE", true));

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: \"Fase recusada\")");
    }

    [Fact]
    public void Janela_FaseRecusadaSemEtapaQueAUse_ContinuaConforme()
    {
        ItemConformidade item = EtapasNoCronograma.ItemDaJanelaDaEtapaNaFase(Cronograma(true), Etapas("PROVAS", true));

        item.Ok.Should().BeTrue();
        item.Mensagem.Should().Be("Cronograma: a etapa acontece dentro do período da fase que a abriga");
    }

    [Fact]
    public void Agrupadora_FaseRecusadaEAceitaComEtapa_CitaFase()
    {
        ItemConformidade item = EtapasNoCronograma.ItemDaFaseQueAgrupaEtapas(Cronograma(true), Etapas("PROVAS"));

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: \"Fase recusada\")");
    }

    [Fact]
    public void Agrupadora_EtapaRecusadaPodeAcontecerNaFase_SuspendeCausaECitaEtapa()
    {
        CronogramaDoProcesso cronograma = Cronograma();
        EtapasDoProcesso etapas = EtapasComRecusada();
        ItemConformidade item = EtapasNoCronograma.ItemDaFaseQueAgrupaEtapas(cronograma, etapas);

        EtapasNoCronograma.ConferirFasesQueAgrupamEtapas(cronograma, etapas).Should().BeEmpty();
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(etapas com declaração recusada: \"Prova objetiva de exemplo\")");
    }

    [Fact]
    public void Agrupadora_EtapaAceitaNaFase_NaoCitaEtapaRecusada()
    {
        EtapasDoProcesso etapas = new(Etapas("PROVAS").Etapas) { EtapasRecusadasPelaLeitura = EtapasComRecusada().EtapasRecusadasPelaLeitura };
        ItemConformidade item = EtapasNoCronograma.ItemDaFaseQueAgrupaEtapas(Cronograma(), etapas);

        item.Ok.Should().BeTrue();
        item.Mensagem.Should().Be("Cronograma: toda fase que agrupa etapas tem ao menos uma etapa que acontece nela");
    }

    [Theory]
    [InlineData("cronograma_etapa_declara_a_fase", "Cronograma: toda etapa declara uma fase que está no cronograma")]
    [InlineData("cronograma_etapa_fora_da_janela_da_fase", "Cronograma: a etapa acontece dentro do período da fase que a abriga")]
    [InlineData("cronograma_fase_agrupadora_sem_etapa_pontuada", "Cronograma: toda fase que agrupa etapas tem ao menos uma etapa que acontece nela")]
    public void Item_SemRecusaInteira_MantemDecisaoETexto(string codigo, string mensagem)
    {
        ItemConformidade item = Item(codigo, Cronograma(), Etapas("PROVAS"));

        item.Ok.Should().BeTrue();
        item.Mensagem.Should().Be(mensagem);
    }

    [Theory]
    [InlineData("cronograma_etapa_declara_a_fase")]
    [InlineData("cronograma_etapa_fora_da_janela_da_fase")]
    [InlineData("cronograma_fase_agrupadora_sem_etapa_pontuada")]
    public void Item_ParteDeEtapaAceitaRecusada_NaoCitaEtapaInteira(string codigo)
    {
        EtapaDeclarada etapa = (new ModeloDeEtapa("Prova") { FaseCodigo = "PROVAS", PartesRecusadas = new HashSet<string> { "produtos" } }).Declarar();
        ItemConformidade item = Item(codigo, Cronograma(), new EtapasDoProcesso([etapa]));

        item.Ok.Should().BeTrue();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    [Fact]
    public void Painel_EtapaRecusada_MantemSequenciaDosCodigos()
    {
        EtapasLidas lidas = Ler(Etapa(0, "primeira"), Etapa(1, "segunda"), Etapa(2, "terceira", tipo: "INEXISTENTE"));

        ItensDoCronograma.Avaliar(Lida([], lidas.Etapas, Origem(lidas)), CadastrosDeTeste.Padrao)
            .Select(static item => item.Codigo).Should().Equal(SequenciaEsperada);
    }

    private static CronogramaDoProcesso Cronograma(bool recusada = false) => new([new ModeloDeFase("PROVAS", 1) { AgrupaEtapas = true }.Declarar()])
    {
        FasesRecusadasPelaLeitura = recusada ? [FaseOuEtapaCitada.DaFase("Fase recusada")] : [],
    };

    private static EtapasDoProcesso Etapas(string fase, bool datada = false) => new(
        [(new ModeloDeEtapa("Prova") { FaseCodigo = fase, Inicio = datada ? ModeloDeFase.Abertura : null }).Declarar()]);

    private static EtapasDoProcesso EtapasComRecusada()
    {
        EtapasLidas lidas = Ler(Etapa(0, "primeira", fase: "avaliacao"), Etapa(1, "segunda", tipo: "INEXISTENTE"));
        return EtapasDoProcesso.Das(lidas.Etapas, Origem(lidas));
    }

    private static ItemConformidade Item(string codigo, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) => codigo switch
    {
        "cronograma_etapa_declara_a_fase" => EtapasNoCronograma.ItemDaFaseDeclaradaPelaEtapa(cronograma, etapas),
        "cronograma_etapa_fora_da_janela_da_fase" => EtapasNoCronograma.ItemDaJanelaDaEtapaNaFase(cronograma, etapas),
        _ => EtapasNoCronograma.ItemDaFaseQueAgrupaEtapas(cronograma, etapas),
    };
}
