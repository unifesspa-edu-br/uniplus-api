namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

public sealed class ParteRecusadaPorInteiraNosItensDasEtapasTests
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

    [Theory]
    [InlineData("etapas_em_conjunto")]
    [InlineData("cronograma_ancora_do_recurso_da_etapa")]
    public void Item_EtapaDeTipoInexistente_CitaNomeEFicaPendente(string codigo)
    {
        EtapasLidas lidas = Ler(Etapa(0, "primeira"), Etapa(1, "segunda"), Etapa(2, "terceira", tipo: "INEXISTENTE"));
        ItemConformidade item = Item(lidas, codigo);

        lidas.Etapas.Should().HaveCount(2);
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(etapas com declaração recusada: \"Prova objetiva de exemplo\")");
    }

    [Theory]
    [InlineData("etapas_em_conjunto")]
    [InlineData("cronograma_ancora_do_recurso_da_etapa")]
    public void Item_EtapaRecusadaSemNome_CitaPosicao(string codigo)
    {
        EtapaNoDocumento recusada = Etapa(2, "terceira", tipo: "INEXISTENTE");
        recusada = recusada with { Identificacao = recusada.Identificacao with { Nome = null } };
        ItemConformidade item = Item(Ler(Etapa(0, "primeira"), Etapa(1, "segunda"), recusada), codigo);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(etapas com declaração recusada: etapa na posição 3 da lista de etapas do documento)");
    }

    [Theory]
    [InlineData("etapas_em_conjunto", "Etapas: as etapas não repetem identificador nem ordem e compõem a nota final")]
    [InlineData("cronograma_ancora_do_recurso_da_etapa", "Cronograma: o prazo de cada recurso da etapa começa na publicação de um produto preliminar da própria etapa")]
    public void Item_SemEtapaRecusada_MantemDecisaoETexto(string codigo, string mensagem)
    {
        ItemConformidade item = Item(Ler(Etapa(0, "primeira"), Etapa(1, "segunda")), codigo);

        item.Ok.Should().BeTrue();
        item.Mensagem.Should().Be(mensagem);
    }

    [Theory]
    [InlineData("etapas_em_conjunto")]
    [InlineData("cronograma_ancora_do_recurso_da_etapa")]
    public void Item_ParteDeEtapaAceitaRecusada_NaoTrataComoEtapaInteira(string codigo)
    {
        EtapasLidas lidas = Ler(Etapa(0, "primeira", fase: "inexistente"), Etapa(1, "segunda"));
        ItemConformidade item = Item(lidas, codigo);

        lidas.Etapas.Should().HaveCount(2);
        Origem(lidas).PartesRecusadas.Should().NotBeEmpty();
        item.Ok.Should().BeTrue();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    [Fact]
    public void Conjunto_AceitasNaoCompoemERecusadaCompoe_SuspendeCausa()
    {
        EtapaNoDocumento primeira = SemNota(Etapa(0, "primeira"));
        EtapaNoDocumento segunda = SemNota(Etapa(1, "segunda"));
        EtapasLidas lidas = Ler(primeira, segunda, Etapa(2, "terceira", tipo: "INEXISTENTE"));
        EtapasDoProcesso etapas = EtapasDoProcesso.Das(lidas.Etapas, Origem(lidas));

        etapas.Conferir().Should().NotContain(causa => causa.Error.Code == "ProcessoSeletivo.NenhumaEtapaComponeNota");
        etapas.ItemDasEtapasEmConjunto().Ok.Should().BeFalse();
        etapas.ItemDasEtapasEmConjunto().Mensagem.Should().EndWith("(etapas com declaração recusada: \"Prova objetiva de exemplo\")");
        EtapasDoProcesso.Das(lidas.Etapas).Conferir().Should().Contain(causa => causa.Error.Code == "ProcessoSeletivo.NenhumaEtapaComponeNota");
    }

    [Fact]
    public void Conjunto_OrdemRepetidaEntreAceitasComEtapaRecusada_ContinuaRecusando()
    {
        EtapasLidas lidas = Ler(Etapa(0, "primeira"), Etapa(1, "segunda"), Etapa(2, "terceira", tipo: "INEXISTENTE"));
        EtapaDeclarada primeira = new ModeloDeEtapa("Primeira").Declarar();
        EtapaDeclarada segunda = new ModeloDeEtapa("Segunda").Declarar();
        EtapasDoProcesso etapas = new([primeira, segunda]) { EtapasRecusadasPelaLeitura = EtapasDoProcesso.Das(lidas.Etapas, Origem(lidas)).EtapasRecusadasPelaLeitura };

        etapas.Conferir().Select(static causa => causa.Error.Code).Should().Equal("ProcessoSeletivo.OrdemEtapaDuplicada");
        etapas.ItemDasEtapasEmConjunto().Ok.Should().BeFalse();
    }

    [Fact]
    public void Painel_EtapaRecusada_MantemSequenciaDosCodigos()
    {
        EtapasLidas lidas = Ler(Etapa(0, "primeira"), Etapa(1, "segunda"), Etapa(2, "terceira", tipo: "INEXISTENTE"));
        ConfiguracaoDeclarada configuracao = Lida([], lidas.Etapas, Origem(lidas));

        ItensDoCronograma.Avaliar(configuracao, CadastrosDeTeste.Padrao).Select(static item => item.Codigo).Should().Equal(SequenciaEsperada);
    }

    private static EtapaNoDocumento SemNota(EtapaNoDocumento etapa) => etapa with
    {
        Identificacao = etapa.Identificacao with { Carater = Unifesspa.UniPlus.Selecao.Domain.Enums.CaraterEtapa.Eliminatoria, Peso = null },
        Avaliacao = etapa.Avaliacao with { NotaMaxima = null, Forma = null },
    };

    private static ItemConformidade Item(EtapasLidas lidas, string codigo) =>
        ItensDoCronograma.Avaliar(Lida([], lidas.Etapas, Origem(lidas)), CadastrosDeTeste.Padrao).Single(item => item.Codigo == codigo);
}
