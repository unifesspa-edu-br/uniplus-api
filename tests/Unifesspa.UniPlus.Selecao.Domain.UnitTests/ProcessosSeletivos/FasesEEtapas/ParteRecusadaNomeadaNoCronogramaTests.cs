namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class ParteRecusadaNomeadaNoCronogramaTests
{
    [Theory]
    [InlineData("cronograma_fase_sem_unidade_responsavel", "fases[0].unidadeResponsavel")]
    [InlineData("cronograma_fase_sem_definitivo_sem_data_final", "fases[0].produtos")]
    [InlineData("cronograma_vagas_sem_fase_que_produz_resultado", "fases[0].produtos")]
    public void Item_ParteDaFaseRecusada_NomeiaFase(string codigo, string caminho)
    {
        FaseCronograma fase = new ModeloDeFase("codigo-sentinela", 1) { Nome = "Avaliação" }.Adotada();
        ItemConformidade item = Item(Lida([fase], [], ComPartesRecusadas(caminho)), codigo);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: \"Avaliação\")").And.NotContain("sentinela");
    }

    [Theory]
    [InlineData("cronograma_fase_agrupadora_sem_etapa_pontuada")]
    [InlineData("cronograma_etapa_declara_a_fase")]
    public void Item_FaseDaEtapaRecusada_NomeiaEtapa(string codigo)
    {
        EtapaProcesso etapa = new ModeloDeEtapa("Redação").Adotada();
        ItemConformidade item = Item(Lida([], [etapa], ComPartesRecusadas("etapas[0].faseCodigo")), codigo);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(etapas com declaração recusada: \"Redação\")");
    }

    [Theory]
    [InlineData("cronograma_inscricao_propria_sem_fase_de_coleta")]
    [InlineData("cronograma_vagas_sem_fase_que_produz_resultado")]
    [InlineData("cronograma_fases_ausente")]
    public void Item_FaseDeTipoInexistente_CitaPosicao(string codigo)
    {
        IdentificacaoECronogramaLidos lidos = Ler(Identificacao() with { OrigemCandidatos = OrigemCandidatos.InscricaoPropria }, Fase(0, "chave-sentinela", "TIPO-SENTINELA"));
        ItemConformidade item = Item(Configuracao(lidos), codigo);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: fase na posição 1 da lista de fases do documento)")
            .And.NotContain("sentinela").And.NotContain("SENTINELA");
    }

    [Theory]
    [InlineData("cronograma_inscricao_propria_sem_fase_de_coleta")]
    [InlineData("cronograma_vagas_sem_fase_que_produz_resultado")]
    [InlineData("cronograma_fases_ausente")]
    public void Item_ListaDeFasesRecusada_CitaLista(string codigo)
    {
        OrigemNoDocumento origem = OrigemNoDocumento.SoComPartesRecusadas([new("fases", null, null, Causa("fases"))]);
        ItemConformidade item = Item(Lida([], [], origem), codigo);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: lista de fases do documento)");
    }

    [Fact]
    public void Item_EtapaSemFaseSemRecusa_NaoNomeiaParte()
    {
        EtapaProcesso etapa = new ModeloDeEtapa("Redação").Adotada();
        ItemConformidade item = Item(Lida([], [etapa], OrigemNoDocumento.Identidade), "cronograma_etapa_declara_a_fase");

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    private static ItemConformidade Item(ConfiguracaoDeclarada configuracao, string codigo) =>
        ItensDoCronograma.Avaliar(configuracao, CadastrosDeTeste.Padrao).Single(item => item.Codigo == codigo);
}
