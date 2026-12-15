namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class JanelasRecursaisDaEtapaTests
{
    private static EtapaProcesso Etapa(bool notaDoEnem = false, params ProdutoDaEtapa[] produtos)
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.Criar(
            Guid.CreateVersion7(), "PROVA_OBJETIVA", "Prova Objetiva",
            admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: notaDoEnem, exigeCorrecaoIndependente: false).Value!;
        EtapaProcesso etapa = EtapaProcesso.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("etapa").Value!,
            new IdentificacaoDaEtapa("Prova Objetiva", CaraterEtapa.Ambas, tipo, Ordem: 1, FaseCodigo: null),
            new DeclaracaoDaAvaliacaoDaEtapa(
                Peso: 1m, NotaMinima: null, NotaMaxima: null, PassoDoLancamento: null, FormaDeAvaliacao: null,
                RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;
        etapa.DefinirProdutos(produtos).IsSuccess.Should().BeTrue();
        return etapa;
    }

    private static ProdutoDaEtapa Preliminar(string ato) => ProdutoDaEtapa.Criar(ato, PapelDaPublicacaoPrevista.Preliminar);

    private static ProdutoDaEtapa Definitivo(string ato) => ProdutoDaEtapa.Criar(ato, PapelDaPublicacaoPrevista.Definitivo);

    private const string ForaDosPreliminares = "EtapaProcesso.AncoraNaoEhProdutoPreliminarDaEtapa";
    private const string Duplicado = "EtapaProcesso.RecursoDuplicadoNaEtapa";

    private static IEnumerable<(string? Campo, string Codigo)> Recusas(EtapaProcesso etapa, params Guid[] publicacoes) =>
        etapa.RecusasDasPublicacoesDeReferencia(publicacoes).Select(static recusa => (recusa.Field, recusa.Error.Code));

    private static Guid IdDo(EtapaProcesso etapa, string ato) => etapa.Produtos.Single(produto => produto.AtoCodigo == ato).Id;

    [Fact(DisplayName = "O recurso sobre um resultado preliminar da etapa é aceito")]
    public void Recusas_ResultadoPreliminarDaEtapa_NaoRecusa()
    {
        EtapaProcesso etapa = Etapa(false, Preliminar("GABARITO"));

        Recusas(etapa, etapa.Produtos.Single().Id).Should().BeEmpty();
    }

    [Fact(DisplayName = "O recurso sobre um produto definitivo da etapa é recusado no campo do próprio recurso")]
    public void Recusas_AtoDefinitivo_Recusa()
    {
        EtapaProcesso etapa = Etapa(false, Definitivo("GABARITO"));

        Recusas(etapa, etapa.Produtos.Single().Id).Should().Equal(("recursos[0].atoAncoraCodigo", ForaDosPreliminares));
    }

    [Fact(DisplayName = "O recurso sobre um produto que a etapa não publica é recusado")]
    public void Recusas_ProdutoDeOutraEtapa_Recusa()
    {
        EtapaProcesso etapa = Etapa(false, Preliminar("GABARITO"));

        Recusas(etapa, Guid.CreateVersion7()).Should().Equal(("recursos[0].atoAncoraCodigo", ForaDosPreliminares));
    }

    [Fact(DisplayName = "O recurso sem publicação de referência encontrada é recusado")]
    public void Recusas_SemResultadoPreliminar_Recusa()
    {
        EtapaProcesso etapa = Etapa(false, Preliminar("GABARITO"));

        Recusas(etapa, Guid.Empty).Should().Equal(("recursos[0].atoAncoraCodigo", ForaDosPreliminares));
    }

    [Fact(DisplayName = "A etapa de nota do ENEM não confere o resultado preliminar: quem recusa é a regra do processo, que aponta o recurso da fase")]
    public void Recusas_EtapaDoEnem_NaoConfereOResultadoPreliminar()
    {
        EtapaProcesso etapa = Etapa(true, Definitivo("GABARITO"));

        Recusas(etapa, Guid.CreateVersion7(), Guid.Empty, Guid.Empty).Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem recursos não há o que recusar")]
    public void Recusas_SemRecursos_NaoRecusa()
    {
        Recusas(Etapa()).Should().BeEmpty();
    }

    [Fact(DisplayName = "Dois recursos sobre o mesmo resultado preliminar são recusados no segundo, com a mensagem que pede um só recurso para cada resultado")]
    public void Recusas_DoisRecursosNoMesmoPreliminar_Recusa()
    {
        EtapaProcesso etapa = Etapa(false, Preliminar("GABARITO"));
        Guid preliminar = etapa.Produtos.Single().Id;

        FieldError recusa = etapa.RecusasDasPublicacoesDeReferencia([preliminar, preliminar]).Single();

        (recusa.Field, recusa.Error.Code, recusa.Error.Message).Should().Be((
            "recursos[1].atoAncoraCodigo",
            Duplicado,
            "Cada resultado preliminar da etapa abre um prazo só: declare um único recurso para cada um."));
    }

    [Fact(DisplayName = "Recursos sobre resultados preliminares diferentes são aceitos")]
    public void Recusas_PreliminaresDiferentes_NaoRecusa()
    {
        EtapaProcesso etapa = Etapa(false, Preliminar("GABARITO"), Preliminar("RESULTADO_DA_PROVA"));

        Recusas(etapa, [IdDo(etapa, "GABARITO"), IdDo(etapa, "RESULTADO_DA_PROVA")]).Should().BeEmpty();
    }

    [Fact(DisplayName = "Cada recurso fora dos preliminares é recusado no seu campo, sem entrar na repetição, e a repetição dos demais sai depois")]
    public void Recusas_ForaDosPreliminaresERepetidos_SaemTodasSemContarOsRecusados()
    {
        EtapaProcesso etapa = Etapa(false, Preliminar("GABARITO"), Definitivo("RESULTADO_DA_PROVA"));
        Guid preliminar = IdDo(etapa, "GABARITO");
        Guid definitivo = IdDo(etapa, "RESULTADO_DA_PROVA");

        Recusas(etapa, definitivo, preliminar, definitivo, preliminar, Guid.Empty).Should().Equal(
            ("recursos[0].atoAncoraCodigo", ForaDosPreliminares),
            ("recursos[2].atoAncoraCodigo", ForaDosPreliminares),
            ("recursos[4].atoAncoraCodigo", ForaDosPreliminares),
            ("recursos[3].atoAncoraCodigo", Duplicado));
    }
}
