namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// O grafo do formulário com grupos repetíveis (UNI-REQ-0146): o campo do grupo só é citado dentro
/// do próprio grupo, e só pelos campos seguintes; as regras do grupo e dos campos citam o que o
/// formulário conhece antes da posição do grupo.
/// </summary>
public sealed class GrafoDoGrupoTests
{
    private static readonly HashSet<string> NenhumConhecidoAntes = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, IReadOnlyCollection<string>> SemDerivacoes = new(StringComparer.Ordinal);

    [Theory]
    [InlineData("IDADE_MEMBRO_FAMILIA", GrafoFormularioErrorCodes.CitaDadoNaoConhecido)]
    [InlineData("RESUMO", null)]
    public void ValidarColeta_DadoCalculadoCitadoDepoisDoGrupo_DistingueValorPorMembroDeResumo(string citado, string? esperado)
    {
        Dictionary<string, IReadOnlyCollection<string>> derivacoes = new(StringComparer.Ordinal)
        {
            ["IDADE_MEMBRO_FAMILIA"] = ["DATA_NASCIMENTO_MEMBRO_FAMILIA"],
            ["RESUMO"] = ["DATA_NASCIMENTO_MEMBRO_FAMILIA"],
        };
        DomainError? erro = GrafoDoFormulario.ValidarColeta([Item("RENDA", 2, citado)], [], NenhumConhecidoAntes,
            derivacoes, [Grupo("COMPOSICAO", 1, [], Subitem("DATA_NASCIMENTO_MEMBRO_FAMILIA", 0))]);
        (erro?.Code).Should().Be(esperado);
    }

    [Fact]
    public void ValidarColeta_ItemQueCitaCampoDoGrupo_RecusaComoMembroForaDoGrupo()
    {
        DomainError? erro = Validar(
            [Item("RENDA", 2, "PARENTESCO_MEMBRO_FAMILIA")],
            [Grupo("COMPOSICAO", 1, [], Subitem("PARENTESCO_MEMBRO_FAMILIA", 0))]);

        erro!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoDeMembroForaDoGrupo);
    }

    [Fact]
    public void ValidarColeta_CampoQueCitaCampoDeOutroGrupo_RecusaComoMembroForaDoGrupo()
    {
        DomainError? erro = Validar(
            [],
            [Grupo("COMPOSICAO", 1, [], Subitem("PARENTESCO_MEMBRO_FAMILIA", 0)), Grupo("BENS", 2, [], Subitem("VALOR", 0, "PARENTESCO_MEMBRO_FAMILIA"))]);

        erro!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoDeMembroForaDoGrupo);
    }

    [Fact]
    public void ValidarColeta_RegraDoGrupoQueCitaCampoDeOutroGrupo_RecusaComoMembroForaDoGrupo()
    {
        DomainError? erro = Validar(
            [],
            [Grupo("COMPOSICAO", 1, [], Subitem("PARENTESCO_MEMBRO_FAMILIA", 0)), Grupo("BENS", 2, ["PARENTESCO_MEMBRO_FAMILIA"], Subitem("VALOR", 0))]);

        erro!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoDeMembroForaDoGrupo);
    }

    [Fact]
    public void ValidarColeta_ExibicaoDaSecaoQueCitaCampoDoGrupo_RecusaComoMembroForaDoGrupo()
    {
        DomainError? erro = GrafoDoFormulario.ValidarColeta(
            [],
            [new PaginaDoGrafo("RENDA", 1, ["PARENTESCO_MEMBRO_FAMILIA"])],
            NenhumConhecidoAntes,
            SemDerivacoes,
            [Grupo("COMPOSICAO", 1, [], Subitem("PARENTESCO_MEMBRO_FAMILIA", 0))]);

        erro!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoDeMembroForaDoGrupo);
    }

    [Fact]
    public void ValidarColeta_ExibicaoDaSecaoSoComGrupo_NaoCitaItemPosteriorAoGrupo()
    {
        DomainError? erro = GrafoDoFormulario.ValidarColeta(
            [Item("RENDA", 2)],
            [new PaginaDoGrafo("FAMILIA", 1, ["RENDA"])],
            NenhumConhecidoAntes,
            SemDerivacoes,
            [new GrupoDoGrafo("COMPOSICAO", 1, "FAMILIA", [], [Subitem("PARENTESCO_MEMBRO_FAMILIA", 0)])]);

        erro!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

    [Fact]
    public void CitacaoInvalida_TermoQueCitaCampoDoGrupo_RecusaComoMembroForaDoGrupo()
    {
        GrupoDoGrafo grupo = Grupo("COMPOSICAO", 1, [], Subitem("PARENTESCO_MEMBRO_FAMILIA", 0));

        DomainError? erro = GrafoDoFormulario.CitacaoInvalida(
            [], [], [new TermoDoGrafo("BANCO_CENTRAL", ["PARENTESCO_MEMBRO_FAMILIA"])], Dependencias([]), [grupo]);

        erro!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoDeMembroForaDoGrupo);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(2, GrafoFormularioErrorCodes.CitaDadoPosterior)]
    public void ValidarColeta_IdadeDoMembro_DependeDeNascimentoAnterior(int ordem, string? esperado)
    {
        DomainError? erro = Validar([], [Grupo("COMPOSICAO", 1, [],
            Subitem("DATA_NASCIMENTO_MEMBRO_FAMILIA", ordem),
            Subitem("RENDA_DO_MEMBRO", 1, "MAIOR_IDADE_MEMBRO_FAMILIA"))]);

        erro?.Code.Should().Be(esperado);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(2, GrafoFormularioErrorCodes.CitaDadoPosterior)]
    public void ValidarColeta_CampoQueCitaOutroCampoDoGrupo_SoAceitaOAnterior(int ordemDoCitado, string? esperado)
    {
        DomainError? erro = Validar(
            [],
            [Grupo("COMPOSICAO", 1, [], Subitem("PARENTESCO_MEMBRO_FAMILIA", ordemDoCitado), Subitem("SOB_GUARDA_MEMBRO_FAMILIA", 1, "PARENTESCO_MEMBRO_FAMILIA"))]);

        erro?.Code.Should().Be(esperado);
        (erro is null).Should().Be(esperado is null);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(2, GrafoFormularioErrorCodes.CitaDadoPosterior)]
    public void ValidarColeta_CampoDoGrupoQueCitaItem_SoAceitaOItemAnteriorAoGrupo(int ordemDoItem, string? esperado)
    {
        DomainError? erro = Validar(
            [Item("CONCORRER_RENDA", ordemDoItem)],
            [Grupo("COMPOSICAO", 1, [], Subitem("RENDA_DO_MEMBRO", 0, "CONCORRER_RENDA"))]);

        erro?.Code.Should().Be(esperado);
        (erro is null).Should().Be(esperado is null);
    }

    [Fact]
    public void ValidarColeta_RegraDoGrupoQueCitaItemPosterior_Recusa()
    {
        DomainError? erro = Validar(
            [Item("CONCORRER_RENDA", 2)],
            [Grupo("COMPOSICAO", 1, ["CONCORRER_RENDA"], Subitem("PARENTESCO_MEMBRO_FAMILIA", 0))]);

        erro!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

    [Theory]
    [InlineData("RENDA", "IDADE")]
    [InlineData("COMPOSICAO", "IDADE")]
    [InlineData("BENS", "RENDA")]
    [InlineData("BENS", "COMPOSICAO")]
    public void ValidarColeta_CodigoRepetidoEntreDadosEGrupos_Recusa(string codigoDoSegundoGrupo, string campoDoSegundoGrupo)
    {
        DomainError? erro = Validar(
            [Item("RENDA", 0)],
            [Grupo("COMPOSICAO", 1, [], Subitem("PARENTESCO_MEMBRO_FAMILIA", 0)), Grupo(codigoDoSegundoGrupo, 2, [], Subitem(campoDoSegundoGrupo, 0))]);

        erro!.Code.Should().Be(GrafoFormularioErrorCodes.DadoDuplicado);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ValidarColeta_GrupoComCodigoDeDadoDerivadoOuPressuposto_Recusa(bool derivado)
    {
        HashSet<string> conhecidosAntes = new(derivado ? [] : ["RENDA_PER_CAPITA"], StringComparer.Ordinal);
        Dictionary<string, IReadOnlyCollection<string>> derivacoes = new(StringComparer.Ordinal);
        if (derivado)
        {
            derivacoes["RENDA_PER_CAPITA"] = [];
        }

        DomainError? erro = GrafoDoFormulario.ValidarColeta(
            [], [], conhecidosAntes, derivacoes, [Grupo("RENDA_PER_CAPITA", 1, [], Subitem("PARENTESCO_MEMBRO_FAMILIA", 0))]);

        erro!.Code.Should().Be(GrafoFormularioErrorCodes.DadoDuplicado);
    }

    [Fact]
    public void ValidarColeta_CampoDoGrupoComCodigoDeDadoDerivado_Recusa()
    {
        Dictionary<string, IReadOnlyCollection<string>> derivacoes = new(StringComparer.Ordinal) { ["RENDA_PER_CAPITA"] = [] };

        DomainError? erro = GrafoDoFormulario.ValidarColeta(
            [], [], NenhumConhecidoAntes, derivacoes, [Grupo("COMPOSICAO", 1, [], Subitem("RENDA_PER_CAPITA", 0))]);

        erro!.Code.Should().Be(GrafoFormularioErrorCodes.DadoDuplicado);
    }

    [Fact]
    public void ValidarColeta_GrupoNaOrdemDeUmItem_Recusa()
    {
        DomainError? erro = Validar([Item("RENDA", 1)], [Grupo("COMPOSICAO", 1, [], Subitem("PARENTESCO_MEMBRO_FAMILIA", 0))]);

        erro!.Code.Should().Be(GrafoFormularioErrorCodes.OrdemDuplicada);
    }

    [Fact]
    public void ValidarColeta_DoisCamposDoGrupoNaMesmaOrdem_Recusa()
    {
        DomainError? erro = Validar([], [Grupo("COMPOSICAO", 1, [], Subitem("PARENTESCO_MEMBRO_FAMILIA", 0), Subitem("IDADE", 0))]);

        erro!.Code.Should().Be(GrafoFormularioErrorCodes.OrdemDuplicada);
    }

    private static DomainError? Validar(IReadOnlyList<ItemDoGrafo> itens, IReadOnlyList<GrupoDoGrafo> grupos) =>
        GrafoDoFormulario.ValidarColeta(itens, [], NenhumConhecidoAntes, SemDerivacoes, grupos);

    private static DependenciasDoFormulario Dependencias(IReadOnlyList<ItemDoGrafo> itens) =>
        GrafoDoFormulario.Dependencias(itens, NenhumConhecidoAntes, SemDerivacoes);

    private static ItemDoGrafo Item(string dado, int ordem, params string[] citados) => new(dado, ordem, null, citados);

    private static ItemDoGrafo Subitem(string dado, int ordem, params string[] citados) => new(dado, ordem, null, citados);

    private static GrupoDoGrafo Grupo(string codigo, int ordem, string[] citados, params ItemDoGrafo[] subitens) =>
        new(codigo, ordem, null, citados, subitens);
}
