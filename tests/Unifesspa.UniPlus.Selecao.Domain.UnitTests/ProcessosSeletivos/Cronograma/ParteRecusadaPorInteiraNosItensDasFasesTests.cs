namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class ParteRecusadaPorInteiraNosItensDasFasesTests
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
    [InlineData("cronograma_fases_em_conjunto")]
    [InlineData("cronograma_precedencia_entre_fases")]
    [InlineData("cronograma_ancora_do_recurso")]
    [InlineData("cronograma_candidatos_atendidos_das_bancas")]
    public void Item_FaseDeTipoInexistente_CitaPosicaoEFicaPendente(string codigo)
    {
        IdentificacaoECronogramaLidos lidos = Ler(Identificacao(), Fase(0, "primeira"), Fase(1, "segunda", "RECURSO"), Fase(2, "terceira", "INEXISTENTE"));
        ItemConformidade item = Item(Configuracao(lidos), codigo);

        Cronograma(lidos).Fases.Should().HaveCount(2);
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: fase na posição 3 da lista de fases do documento)");
    }

    [Theory]
    [InlineData("cronograma_fases_em_conjunto")]
    [InlineData("cronograma_precedencia_entre_fases")]
    [InlineData("cronograma_ancora_do_recurso")]
    [InlineData("cronograma_candidatos_atendidos_das_bancas")]
    public void Item_SemFaseRecusadaPorInteiro_MantemDecisaoETexto(string codigo)
    {
        IdentificacaoECronogramaLidos lidos = Ler(Identificacao(), Fase(0, "primeira"), Fase(1, "segunda", "RECURSO"));
        ItemConformidade item = Item(Configuracao(lidos), codigo);

        item.Ok.Should().BeTrue();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    [Theory]
    [InlineData("cronograma_fases_em_conjunto")]
    [InlineData("cronograma_precedencia_entre_fases")]
    [InlineData("cronograma_ancora_do_recurso")]
    [InlineData("cronograma_candidatos_atendidos_das_bancas")]
    public void Item_ParteDeFaseAceitaRecusada_NaoTrataComoFaseInteira(string codigo)
    {
        FaseCronograma fase = new ModeloDeFase("AVALIACAO", 1) { Nome = "Avaliação" }.Adotada();
        ItemConformidade item = Item(Lida([fase], [], ComPartesRecusadas("fases[0].unidadeResponsavel")), codigo);

        item.Ok.Should().BeTrue();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    [Fact]
    public void Precedencia_NaoLidaComFaseRecusada_ContinuaConforme()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Identificacao(), Fase(0, "primeira"), Fase(1, "segunda", "RECURSO"), Fase(2, "terceira", "INEXISTENTE"));
        ItemConformidade item = Cronograma(lidos).ItemDaPrecedenciaEntreFases(PrecedenciasDosCadastros.NaoLidas);

        item.Ok.Should().BeTrue();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    [Fact]
    public void Painel_FaseRecusada_MantemSequenciaDosCodigos()
    {
        IdentificacaoECronogramaLidos recusado = Ler(Identificacao(), Fase(0, "primeira"), Fase(1, "segunda", "RECURSO"), Fase(2, "terceira", "INEXISTENTE"));

        ItensDoCronograma.Avaliar(Configuracao(recusado), CadastrosDeTeste.Padrao).Select(static item => item.Codigo).Should().Equal(SequenciaEsperada);
    }

    private static ItemConformidade Item(ConfiguracaoDeclarada configuracao, string codigo) =>
        ItensDoCronograma.Avaliar(configuracao, CadastrosDeTeste.Padrao).Single(item => item.Codigo == codigo);
}
