namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;

public sealed class ResumoDoGrupoNoGrafoTests
{
    private static readonly IReadOnlySet<string> Conhecidos = new HashSet<string>(StringComparer.Ordinal);
    private static readonly IReadOnlyDictionary<string, IReadOnlyCollection<string>> Derivacoes =
        new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal) { ["TOTAL"] = ["RENDA"] };

    [Theory]
    [InlineData(0, GrafoFormularioErrorCodes.CitaDadoPosterior)]
    [InlineData(2, null)]
    public void ValidarColeta_ItemQueCitaResumo_ExigeGrupoAnterior(int ordem, string? esperado)
    {
        DomainError? erro = GrafoDoFormulario.ValidarColeta([new("OUTRO", ordem, null, ["TOTAL"])], [], Conhecidos, Derivacoes, [Grupo()]);
        erro?.Code.Should().Be(esperado);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ValidarColeta_ResumoNaRegraDoGrupoOuDoCampo_Recusa(bool regraDoGrupo)
    {
        GrupoDoGrafo grupo = Grupo(regraDoGrupo ? ["TOTAL"] : [], regraDoGrupo ? [] : ["TOTAL"]);
        DomainError? erro = GrafoDoFormulario.ValidarColeta([], [], Conhecidos, Derivacoes, [grupo]);
        erro!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

    [Theory]
    [InlineData(1, GrafoFormularioErrorCodes.CitaDadoPosterior)]
    [InlineData(2, null)]
    public void ValidarColeta_PaginaQueCitaResumo_ExigeGrupoAnterior(int paginaDoGrupo, string? esperado)
    {
        GrupoDoGrafo grupo = Grupo() with { PaginaCodigo = paginaDoGrupo == 1 ? "PAGINA" : null };
        DomainError? erro = GrafoDoFormulario.ValidarColeta([new("OUTRO", 2, "PAGINA", [])],
            [new("PAGINA", 1, ["TOTAL"])], Conhecidos, Derivacoes, [grupo]);
        erro?.Code.Should().Be(esperado);
    }

    [Fact]
    public void CitacaoInvalida_TermoQueCitaResumoDepoisDoGrupo_Aceita()
    {
        GrupoDoGrafo grupo = Grupo();
        DependenciasDoFormulario dependencias = GrafoDoFormulario.Dependencias([], Conhecidos, Derivacoes, [grupo]);
        DomainError? erro = GrafoDoFormulario.CitacaoInvalida([], [], [new("TERMO", ["TOTAL"])], dependencias, [grupo]);
        erro.Should().BeNull();
    }

    private static GrupoDoGrafo Grupo(string[]? citados = null, string[]? citadosDoCampo = null) =>
        new("FAMILIA", 1, null, citados ?? [], [new("RENDA", 0, null, citadosDoCampo ?? [])]);
}
