namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class ParteRecusadaPorInteiraNosItensDeCompletudeDasFasesTests
{
    [Theory]
    [InlineData("cronograma_fase_que_coleta_inscricao_sem_janela")]
    [InlineData("cronograma_fase_sem_unidade_responsavel")]
    [InlineData("cronograma_fase_sem_definitivo_sem_data_final")]
    [InlineData("cronograma_janela_de_isencao")]
    public void Item_FaseDeTipoInexistente_CitaPosicaoEFicaPendente(string codigo)
    {
        IdentificacaoECronogramaLidos lidos = Ler(Identificacao(), Completa(0, "primeira"), Completa(1, "segunda", "RECURSO"), Fase(2, "terceira", "INEXISTENTE"));
        ItemConformidade item = Item(Cronograma(lidos), codigo);

        Cronograma(lidos).Fases.Should().HaveCount(2);
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: fase na posição 3 da lista de fases do documento)");
    }

    [Theory]
    [InlineData("cronograma_fase_que_coleta_inscricao_sem_janela")]
    [InlineData("cronograma_fase_sem_unidade_responsavel")]
    [InlineData("cronograma_fase_sem_definitivo_sem_data_final")]
    [InlineData("cronograma_janela_de_isencao")]
    public void Item_SemFaseRecusadaPorInteiro_MantemDecisaoETexto(string codigo)
    {
        IdentificacaoECronogramaLidos lidos = Ler(Identificacao(), Completa(0, "primeira"), Completa(1, "segunda", "RECURSO"));
        ItemConformidade item = Item(Cronograma(lidos), codigo);

        item.Ok.Should().BeTrue();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    [Theory]
    [InlineData("cronograma_fase_que_coleta_inscricao_sem_janela")]
    [InlineData("cronograma_fase_sem_unidade_responsavel")]
    [InlineData("cronograma_fase_sem_definitivo_sem_data_final")]
    [InlineData("cronograma_janela_de_isencao")]
    public void Item_ParteDeFaseAceitaRecusada_NaoTrataComoFaseInteira(string codigo)
    {
        FaseCronograma fase = new ModeloDeFase("AVALIACAO", 1) { Nome = "Avaliação", Fim = ModeloDeFase.Abertura }.Adotada();
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do([fase], ComPartesRecusadas("fases[0].bancasRequeridas"));
        ItemConformidade item = Item(cronograma, codigo);

        item.Ok.Should().BeTrue();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    [Theory]
    [InlineData("cronograma_fase_sem_unidade_responsavel", "unidadeResponsavel")]
    [InlineData("cronograma_fase_sem_definitivo_sem_data_final", "produtos")]
    public void Item_ParteDeFaseAceitaEFaseInteiraRecusadas_CitaAmbasUmaVez(string codigo, string parte)
    {
        FaseCronograma fase = new ModeloDeFase("AVALIACAO", 1) { Nome = "Avaliação" }.Adotada();
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do([fase], ComPartesRecusadas($"fases[0].{parte}", $"fases[0].{parte}", "fases"));
        ItemConformidade item = Item(cronograma, codigo);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: \"Avaliação\"; fase na posição 3 da lista de fases do documento)");
    }

    [Fact]
    public void JanelaDeIsencao_FaseRecusadaSemFuso_CitaFaseEFicaPendente()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Identificacao(), Completa(0, "primeira"), Completa(1, "segunda", "RECURSO"), Fase(2, "terceira", "INEXISTENTE"));
        ItemConformidade item = Cronograma(lidos).ItensDaCompletude(null).Single(static item => item.Codigo == "cronograma_janela_de_isencao");

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: fase na posição 3 da lista de fases do documento)");
    }

    private static FaseNoDocumento Completa(int posicao, string chave, string tipo = "INSCRICAO") =>
        Fase(posicao, chave, tipo) with { Janela = new(ModeloDeFase.Abertura, ModeloDeFase.Abertura.AddDays(10)) };

    private static ItemConformidade Item(CronogramaDoProcesso cronograma, string codigo) =>
        cronograma.ItensDaCompletude(TimeZoneInfo.Utc).Single(item => item.Codigo == codigo);
}
