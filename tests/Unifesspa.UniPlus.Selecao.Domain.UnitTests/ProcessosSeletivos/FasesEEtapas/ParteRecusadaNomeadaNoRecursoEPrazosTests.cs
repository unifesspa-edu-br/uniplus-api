namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Prazos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class ParteRecusadaNomeadaNoRecursoEPrazosTests
{
    [Theory]
    [InlineData("cronograma_procedimento_de_recurso", "etapas[0].recursos")]
    [InlineData("cronograma_formulario_do_recurso", "etapas[0].recursos")]
    [InlineData("cronograma_formulario_do_recurso", "etapas[0].faseCodigo")]
    [InlineData("cronograma_ancora_do_recurso_da_etapa", "etapas[0].recursos")]
    [InlineData("cronograma_conclusao_do_ciclo_recursal", "etapas[0].produtos")]
    public void Item_ParteDaEtapaRecusada_NomeiaEtapa(string codigo, string caminho)
    {
        ArgumentNullException.ThrowIfNull(codigo);
        EtapaProcesso etapa = new ModeloDeEtapa("Redação").Adotada();
        ItemConformidade item = Item(Lida([], [etapa], ComPartesRecusadas(caminho)), codigo);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(etapas com declaração recusada: \"Redação\")");
    }

    [Theory]
    [InlineData("cronograma_procedimento_de_recurso", "fases[0].regraRecurso")]
    [InlineData("cronograma_procedimento_de_recurso", "fases[0].regraRecurso.procedimentos")]
    [InlineData("cronograma_formulario_do_recurso", "fases[0].regraRecurso")]
    [InlineData("cronograma_ancora_do_recurso", "fases[0].regraRecurso")]
    [InlineData("cronograma_conclusao_do_ciclo_recursal", "fases[0].produtos")]
    public void Item_ParteDaFaseRecusada_NomeiaFase(string codigo, string caminho)
    {
        ArgumentNullException.ThrowIfNull(codigo);
        FaseCronograma fase = new ModeloDeFase("codigo-sentinela", 1) { Nome = "Avaliação" }.Adotada();
        ItemConformidade item = Item(Lida([fase], [], ComPartesRecusadas(caminho)), codigo);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: \"Avaliação\")").And.NotContain("sentinela");
    }

    [Theory]
    [InlineData("cronograma_procedimento_de_recurso")]
    [InlineData("cronograma_formulario_do_recurso")]
    [InlineData("algoritmo_contagem_prazo_nao_declarado")]
    [InlineData("calendario_vigente_ausente")]
    public void Item_TipoDeFaseInexistente_CitaPosicaoSemDadosDigitados(string codigo)
    {
        ArgumentNullException.ThrowIfNull(codigo);
        IdentificacaoECronogramaLidos lidos = Ler(Identificacao() with { AlgoritmoContagemPrazo = null }, Fase(0, "chave-sentinela", "TIPO-SENTINELA"));
        ItemConformidade item = Item(Configuracao(lidos), codigo);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: fase na posição 1 da lista de fases do documento)")
            .And.NotContain("sentinela").And.NotContain("SENTINELA");
    }

    [Theory]
    [InlineData("cronograma_procedimento_de_recurso")]
    [InlineData("cronograma_formulario_do_recurso")]
    [InlineData("calendario_vigente_ausente")]
    public void Item_ListaDeFasesRecusada_CitaLista(string codigo)
    {
        ArgumentNullException.ThrowIfNull(codigo);
        OrigemNoDocumento origem = OrigemNoDocumento.SoComPartesRecusadas([new("fases", null, null, Causa("fases"))]);
        ItemConformidade item = Item(Lida([], [], origem), codigo);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: lista de fases do documento)");
    }

    [Theory]
    [InlineData("cronograma_procedimento_de_recurso")]
    [InlineData("cronograma_formulario_do_recurso")]
    public void Item_ListaDeEtapasRecusada_CitaLista(string codigo)
    {
        ArgumentNullException.ThrowIfNull(codigo);
        OrigemNoDocumento origem = OrigemNoDocumento.SoComPartesRecusadas([new("etapas", null, null, Causa("etapas"))]);
        ItemConformidade item = Item(Lida([], [], origem), codigo);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(etapas com declaração recusada: lista de etapas do documento)");
    }

    [Theory]
    [InlineData("algoritmo_contagem_prazo_nao_declarado")]
    [InlineData("calendario_vigente_ausente")]
    public void Contagem_RegraDaFaseRecusada_NomeiaFase(string codigo)
    {
        ArgumentNullException.ThrowIfNull(codigo);
        FaseCronograma fase = new ModeloDeFase("codigo-sentinela", 1) { Nome = "Avaliação" }.Adotada();
        IdentificacaoECronogramaLidos lidos = Ler(Identificacao() with { AlgoritmoContagemPrazo = null });
        ItemConformidade item = Item(Lida([fase], [], ComPartesRecusadas("fases[0].regraRecurso"), Configuracao(lidos)), codigo);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: \"Avaliação\")").And.NotContain("sentinela");
    }

    [Fact]
    public void Formulario_SomenteFormulariosRecusados_NaoNomeiaParte()
    {
        ItemConformidade item = Item(Lida([], [], ComPartesRecusadas("formularios")), "cronograma_formulario_do_recurso");

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    [Fact]
    public void Ciclo_PreliminarSemDefinitivo_NaoNomeiaParte()
    {
        EtapaProcesso etapa = new ModeloDeEtapa("Redação") { Produtos = [ModeloDeEtapa.Preliminar("RESULTADO_PROVA")] }.Adotada();
        ItemConformidade item = Item(Lida([], [etapa], OrigemNoDocumento.Identidade), "cronograma_conclusao_do_ciclo_recursal");

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    private static ItemConformidade Item(ConfiguracaoDeclarada configuracao, string codigo) =>
        codigo.StartsWith("cronograma_", StringComparison.Ordinal)
            ? ItensDoCronograma.Avaliar(configuracao, CadastrosDeTeste.Padrao).Single(item => item.Codigo == codigo)
            : ItensDaContagemDePrazos.Avaliar(configuracao, ContextoDeContagemDePrazos.SemCalendario).Single(item => item.Codigo == codigo);
}
