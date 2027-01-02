namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Contratos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

/// <summary>
/// A origem liga a posição canônica de cada item da declaração à posição dele no documento recebido e guarda as partes que a
/// leitura recusou; a declaração que vem da raiz tem a identidade, e o assunto das declarações entrega as partes recusadas.
/// </summary>
public sealed class OrigemNoDocumentoTests
{
    private static readonly string[] ListasDaConferencia =
    [
        "fases",
        "fases[1].produtos",
        "fases[1].bancasRequeridas",
        "etapas",
        "etapas[2].produtos",
        "etapas[2].bancas",
        "etapas[0].recursos",
        "formularios",
        "formularios[1].itens",
        "formularios[1].grupos",
        "formularios[1].grupos[0].subitens",
        "distribuicaoVagas",
        "criterios",
        "criterios[0].areas",
        "regrasEliminacao",
        "exigencias",
        "termos",
        "motivosDeDecisao",
    ];

    public static TheoryData<string> ListasQueAConferenciaApontaPorPosicao => [.. ListasDaConferencia];

    [Theory(DisplayName = "A declaração que vem da raiz tem a identidade: a posição de origem é a canônica em cada lista")]
    [MemberData(nameof(ListasQueAConferenciaApontaPorPosicao))]
    public void Declaracao_DaRaiz_TemAIdentidadeEmCadaLista(string lista)
    {
        OrigemNoDocumento origem = ConfiguracaoDeclaradaDeTeste.Vazia().Origem;

        origem.Should().BeSameAs(OrigemNoDocumento.Identidade);
        origem.PosicaoDeOrigem(lista, 0).Should().Be(0);
        origem.PosicaoDeOrigem(lista, 7).Should().Be(7);
    }

    [Fact(DisplayName = "A declaração que vem da raiz não tem parte recusada")]
    public void Declaracao_DaRaiz_NaoTemParteRecusada() =>
        ConfiguracaoDeclaradaDeTeste.Vazia().Origem.PartesRecusadas.Should().BeEmpty();

    [Fact(DisplayName = "A lista guardada na origem devolve a posição de origem de cada posição canônica")]
    public void PosicaoDeOrigem_ListaGuardada_DevolveAPosicaoDoDocumento()
    {
        OrigemNoDocumento origem = new(new Dictionary<string, IReadOnlyList<int>> { ["etapas"] = [2, 0, 1] }, []);

        Enumerable.Range(0, 3).Select(posicao => origem.PosicaoDeOrigem("etapas", posicao)).Should().Equal(2, 0, 1);
    }

    [Fact(DisplayName = "A posição canônica que a lista guardada não tem é recusada")]
    public void PosicaoDeOrigem_PosicaoForaDaLista_Lanca()
    {
        OrigemNoDocumento origem = new(new Dictionary<string, IReadOnlyList<int>> { ["etapas"] = [1, 0] }, []);

        Assert.Throws<ArgumentOutOfRangeException>(() => origem.PosicaoDeOrigem("etapas", 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => origem.PosicaoDeOrigem("etapas", -1));
    }

    [Fact(DisplayName = "A lista sem nome não tem posição de origem")]
    public void PosicaoDeOrigem_ListaSemNome_Lanca() =>
        Assert.Throws<ArgumentException>(() => OrigemNoDocumento.Identidade.PosicaoDeOrigem(string.Empty, 0));

    [Fact(DisplayName = "A parte recusada guarda o caminho, a chave, a posição de origem e a causa que a leitura deu")]
    public void ParteRecusada_GuardaOQueALeituraSabe()
    {
        FieldError causa = new("/cronograma/fases/3/bancasRequeridas/1", new DomainError("A.Leitura", "recusada"));

        ParteRecusada parte = new("fases[0].bancasRequeridas", "banca-a", 1, causa);

        (parte.Caminho, parte.Chave, parte.PosicaoDeOrigem, parte.Causa).Should().Be(("fases[0].bancasRequeridas", "banca-a", 1, causa));
    }

    [Fact(DisplayName = "A parte recusada sem chave guarda a chave ausente, e a posição de origem não é negativa")]
    public void ParteRecusada_SemChave_EPosicaoNaoNegativa()
    {
        FieldError causa = new("/etapas/0", new DomainError("A.Leitura", "recusada"));

        new ParteRecusada("etapas", null, 0, causa).Chave.Should().BeNull();
        Assert.Throws<ArgumentOutOfRangeException>(() => new ParteRecusada("etapas", null, -1, causa));
    }

    [Fact(DisplayName = "O assunto das declarações entrega as partes recusadas na ordem em que o documento as traz, com a causa como ponteiro")]
    public void AssuntoDasDeclaracoes_EntregaAsPartesRecusadasNaOrdemDeEntrada()
    {
        FieldError[] daLeitura =
        [
            new("/cronograma/fases/0/bancasRequeridas/1", new DomainError("A.Banca", "banca")),
            new("/etapas/2/publicacoesPrevistas/0", new DomainError("A.Produto", "produto")),
            new("/etapas/2/bancas/4", new DomainError("A.Outra", "outra")),
        ];
        ContextoDaConferencia contexto = DeclaracoesComDefeitoParaOEsquema.ContextoComTodosOsDefeitos();

        IReadOnlyList<FieldError> causas = DeclaracoesDe(ComPartesRecusadas(contexto, daLeitura));

        causas.Take(3).Should().Equal(daLeitura);
        causas.Skip(3).Should().Equal([.. contexto.Cronograma.RecusasDasDeclaracoes(), .. contexto.Etapas.RecusasDasDeclaracoes()]);
    }

    [Fact]
    public void SoComPartesEPosicoes_OrigemComListas_PreservaRecusasEReferencias()
    {
        object parte = new();
        ParteRecusada recusa = new("itens", null, 3, new FieldError("/itens/3", new DomainError("teste", "recusa")));
        OrigemNoDocumento origem = OrigemNoDocumento.Reunir([
            OrigemNoDocumento.DasPartes(new Dictionary<string, IReadOnlyList<int>> { ["itens"] = [7] },
                new Dictionary<object, int>(ReferenceEqualityComparer.Instance) { [parte] = 4 }),
            OrigemNoDocumento.SoComPartesRecusadas([recusa])]);

        OrigemNoDocumento reduzida = origem.SoComPartesEPosicoes();
        reduzida.PartesRecusadas.Should().ContainSingle().Which.Should().BeSameAs(recusa);
        reduzida.PosicoesDasPartes[parte].Should().Be(4);
        reduzida.TemLista("itens").Should().BeFalse();
    }

    [Fact(DisplayName = "As partes enviadas sem adoção sobrevivem às operações da origem, sem confundir grupo e formulário de mesmo código")]
    public void PartesEnviadasSemAdocao_OperacoesDaOrigem_Sobrevivem()
    {
        OrigemNoDocumento origem = OrigemNoDocumento.DasPartesNaoAdotadas(["GRUPO_A"], ["FORMULARIO_A"], []);
        OrigemNoDocumento soGrupo = OrigemNoDocumento.DasPartesNaoAdotadas(["GRUPO_A"], [], []);

        origem.GrupoEnviadoSemAdocao("GRUPO_A").Should().BeTrue();
        origem.FormularioPodeTerFicadoDeFora("FORMULARIO_A").Should().BeTrue();
        origem.FormularioPodeTerFicadoDeFora("GRUPO_A").Should().BeFalse();
        soGrupo.FormularioPodeTerFicadoDeFora("GRUPO_A").Should().BeFalse();
        OrigemNoDocumento.Reunir([origem, soGrupo]).GrupoEnviadoSemAdocao("GRUPO_A").Should().BeTrue();
        OrigemNoDocumento.Reunir([origem, soGrupo]).FormularioPodeTerFicadoDeFora("FORMULARIO_A").Should().BeTrue();
        OrigemNoDocumento.Reunir([origem, soGrupo]).FormularioPodeTerFicadoDeFora("GRUPO_A").Should().BeFalse();
        origem.SoComPartesEPosicoes().FormularioPodeTerFicadoDeFora("FORMULARIO_A").Should().BeTrue();
        origem.ComRecusasNaOrdemDeOrigem().GrupoEnviadoSemAdocao("GRUPO_A").Should().BeTrue();
        origem.ComAsListasDaColeta(new Dictionary<string, IReadOnlyList<int>> { ["formularios[0].grupos"] = [1] }).FormularioPodeTerFicadoDeFora("FORMULARIO_A").Should().BeTrue();
    }

    [Fact(DisplayName = "Os dados enviados sem adoção sobrevivem às operações da origem, cada um com o grupo de que é campo")]
    public void DadosEnviadosSemAdocao_OperacoesDaOrigem_Sobrevivem()
    {
        OrigemNoDocumento origem = OrigemNoDocumento.DasPartesNaoAdotadas([], [], [new("CAMPO", "GRUPO_A", true), new("ITEM", null, true)]);
        OrigemNoDocumento[] derivadas =
        [
            origem,
            OrigemNoDocumento.Reunir([OrigemNoDocumento.Identidade, origem]),
            origem.SoComPartesEPosicoes(),
            origem.ComRecusasNaOrdemDeOrigem(),
            origem.ComAsListasDaColeta(new Dictionary<string, IReadOnlyList<int>> { ["formularios[0].itens"] = [1] }),
            origem.ComParteRecusadaNaIdentificacao("nome", new DomainError("teste", "recusa")),
        ];

        derivadas.Should().OnlyContain(static o => o.DadoEnviadoSemAdocao("CAMPO") && o.DadoEnviadoSemAdocao("ITEM") && !o.DadoEnviadoSemAdocao("GRUPO_A"));
        derivadas.Select(static o => o.GrupoDoDadoEnviadoSemAdocao("CAMPO")).Should().AllBe("GRUPO_A");
        derivadas.Select(static o => o.GrupoDoDadoEnviadoSemAdocao("ITEM")).Should().AllBeEquivalentTo((string?)null);
    }

    [Theory(DisplayName = "O dado enviado como item num formulário e como campo de grupo noutro, os dois sem adoção, vale como item")]
    [InlineData(true)]
    [InlineData(false)]
    public void DadosEnviadosSemAdocao_ItemECampoDeGrupo_ValeComoItem(bool itemPrimeiro)
    {
        DadoEnviadoSemAdocao item = new("DADO", null, true);
        DadoEnviadoSemAdocao campo = new("DADO", "GRUPO_A", true);
        OrigemNoDocumento origem = OrigemNoDocumento.Reunir(
        [
            OrigemNoDocumento.DasPartesNaoAdotadas([], [], [itemPrimeiro ? item : campo]),
            OrigemNoDocumento.DasPartesNaoAdotadas([], [], [itemPrimeiro ? campo : item]),
        ]);

        origem.DadoEnviadoSemAdocao("DADO").Should().BeTrue();
        origem.GrupoDoDadoEnviadoSemAdocao("DADO").Should().BeNull();
    }

    [Theory(DisplayName = "O dado enviado num formulário da inscrição e noutro que não é dela só conta para a inscrição pelo primeiro")]
    [InlineData(null, "GRUPO_A", true, null)]
    [InlineData("GRUPO_A", null, false, "GRUPO_A")]
    public void DadosEnviadosSemAdocao_ForaDaInscricao_NaoContamParaEla(string? grupoNaInscricao, string? grupoForaDela, bool itemDaInscricao, string? grupoDaInscricao)
    {
        OrigemNoDocumento origem = OrigemNoDocumento.Reunir(
        [
            OrigemNoDocumento.DasPartesNaoAdotadas([], [], [new("DADO", grupoForaDela, false), new("SO_FORA", grupoForaDela, false)]),
            OrigemNoDocumento.DasPartesNaoAdotadas([], [], [new("DADO", grupoNaInscricao, true)]),
        ]);

        origem.ItemOuCalculoEnviadoSemAdocao("DADO").Should().BeTrue();
        origem.ItemOuCalculoDaInscricaoEnviadoSemAdocao("DADO").Should().Be(itemDaInscricao);
        origem.GrupoDoDadoDaInscricaoEnviadoSemAdocao("DADO").Should().Be(grupoDaInscricao);
        origem.DadoEnviadoSemAdocao("SO_FORA").Should().BeTrue();
        origem.ItemOuCalculoDaInscricaoEnviadoSemAdocao("SO_FORA").Should().BeFalse();
        origem.GrupoDoDadoDaInscricaoEnviadoSemAdocao("SO_FORA").Should().BeNull();
    }

    [Fact(DisplayName = "A recusa de formulário sem código deixa o formulário citado de fora, porque ele pode ter sido o recusado")]
    public void PartesEnviadasSemAdocao_RecusaDeFormularioSemCodigo_PodeTerFicadoDeFora()
    {
        OrigemNoDocumento origem = OrigemNoDocumento.Reunir(
        [
            OrigemNoDocumento.SoComPartesRecusadas([new ParteRecusada("formularios", null, 0, new FieldError("/formularios/0/codigo", new DomainError("teste", "recusa")))]),
            OrigemNoDocumento.DasPartesNaoAdotadas([], [], []),
        ]);

        origem.FormularioPodeTerFicadoDeFora("FORMULARIO_B").Should().BeTrue();
    }

    private static ContextoDaConferencia ComPartesRecusadas(ContextoDaConferencia contexto, FieldError[] causas) =>
        contexto with
        {
            Configuracao = contexto.Configuracao.ComOrigem(
                new OrigemNoDocumento(new Dictionary<string, IReadOnlyList<int>>(), [.. causas.Select(static (causa, posicao) => new ParteRecusada("lista", null, posicao, causa))])),
        };

    private static IReadOnlyList<FieldError> DeclaracoesDe(ContextoDaConferencia contexto) =>
        [.. CausasQueImpedemCongelar.Assuntos.Single(static assunto => assunto.Nome == NomeDoAssunto.Declaracoes).Causas(contexto)];

    [Fact(DisplayName = "O assunto das declarações sem parte recusada entrega só as recusas das declarações que ficaram")]
    public void AssuntoDasDeclaracoes_SemParteRecusada_EntregaSoAsRecusasDasDeclaracoes()
    {
        ContextoDaConferencia contexto = DeclaracoesComDefeitoParaOEsquema.ContextoComTodosOsDefeitos();

        DeclaracoesDe(contexto).Should().Equal([.. contexto.Cronograma.RecusasDasDeclaracoes(), .. contexto.Etapas.RecusasDasDeclaracoes()]);
    }

    [Fact(DisplayName = "A causa de uma declaração que ficou sai com o ponteiro da posição de origem, e a da parte recusada, como a leitura a deu")]
    public void ConferenciaCompleta_ConverteASoDaDeclaracaoEMantemADaParteRecusada()
    {
        FieldError daParte = new("/etapas/9/publicacoesPrevistas/0", new DomainError("A.Produto", "produto"));
        ContextoDaConferencia contexto = DeclaracoesComDefeitoParaOEsquema.ContextoComTodosOsDefeitos();
        OrigemNoDocumento origem = new(
            new Dictionary<string, IReadOnlyList<int>> { ["fases"] = [3, 2, 1, 0], ["etapas"] = [6, 5, 4, 3, 2, 1, 0] },
            [new("etapas[9].produtos", null, 0, daParte)]);
        ContextoDaConferencia lida = contexto with { Configuracao = contexto.Configuracao.ComOrigem(origem) };

        IReadOnlyList<FieldError> convertidas = PonteiroNoDocumento.Converter(CausasQueImpedemCongelar.De(lida), lida.Configuracao.Origem);

        convertidas.Select(static causa => causa.Field).Should()
            .Contain(["/etapas/9/publicacoesPrevistas/0", "/cronograma/fases/2/tipoFaseCodigo", "/etapas/5/chave"]);
        convertidas.Count(static causa => causa.Field == "/etapas/9/publicacoesPrevistas/0").Should().Be(1);
    }
}
