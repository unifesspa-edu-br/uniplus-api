namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ApuracaoDasLinhasEmConflitoTests
{
    private static readonly Guid Inscricao = Guid.NewGuid();
    private static readonly Guid Primeira = Guid.NewGuid();
    private static readonly Guid Segunda = Guid.NewGuid();
    private static readonly IReadOnlyList<PesoDaArea> PesosIguais = [.. AreaDoEnem.Todas.Select(a => new PesoDaArea(a, 1m))];
    private static readonly IReadOnlyList<PesoDaArea> PesosDiferentes = [.. AreaDoEnem.Todas.Select((a, i) => new PesoDaArea(a, i == 0 ? 2m : 1m))];
    private static readonly IReadOnlyDictionary<Guid, string> Grupos = new Dictionary<Guid, string> { [Primeira] = "A", [Segunda] = "B" };
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<PesoDaArea>> Quadro =
        new Dictionary<string, IReadOnlyList<PesoDaArea>> { ["A"] = PesosIguais, ["B"] = PesosDiferentes };

    private static ResultadoDaAreaNoRetorno[] Areas(decimal inicio) =>
        [.. AreaDoEnem.Todas.Select((a, i) => new ResultadoDaAreaNoRetorno(a, inicio + (i * 100m), SituacaoDaProvaNoEnem.Presente))];

    private static ResultadoDoCruzamento Cruzamento(IReadOnlyList<ResultadoDaAreaNoRetorno> areas) =>
        new([], [], [new ConflitoDeLinhas(Inscricao, [new(2, "240000000001", areas), new(3, "240000000002", Areas(200m))])]);

    private static InscritoDaEdicao Inscrito(params Guid[] ofertas) =>
        new(Inscricao, IndiceCegoDoCpf.De(Encoding.UTF8.GetBytes("indice")), ofertas);

    [Fact]
    public void ApurarAsLinhasEmConflito_DuasLinhasEDuasOfertas_ApuraCadaCombinacao()
    {
        ResultadoDaAreaNoRetorno[] areas = Areas(100m);
        IReadOnlyList<AvaliacaoDaLinhaEmConflito> resultado = ApuracaoDaNotaDoEnem.ApurarAsLinhasEmConflito(
            Cruzamento(areas), [Inscrito(Primeira, Segunda)], Grupos, Quadro);
        resultado.Should().HaveCount(4);
        Conferir(resultado, 2, Primeira, "A", 1500m, 5m);
        Conferir(resultado, 2, Segunda, "B", 1600m, 6m);
        Conferir(resultado, 3, Primeira, "A", 2000m, 5m);
        Conferir(resultado, 3, Segunda, "B", 2200m, 6m);
        resultado.Single(a => a.NumeroDaLinha == 2 && a.OfertaCursoId == Segunda).Media
            .Should().Be(ApuracaoDaNotaDoEnem.Apurar(areas, PesosDiferentes));
    }

    private static void Conferir(IReadOnlyList<AvaliacaoDaLinhaEmConflito> resultado, int linha, Guid oferta, string grupo, decimal soma, decimal pesos)
    {
        AvaliacaoDaLinhaEmConflito avaliacao = resultado.Single(a => a.NumeroDaLinha == linha && a.OfertaCursoId == oferta);
        avaliacao.InscricaoId.Should().Be(Inscricao);
        avaliacao.GrupoAreaEnemCodigo.Should().Be(grupo);
        avaliacao.Media.SomaPonderada.Should().Be(soma);
        avaliacao.Media.SomaDosPesos.Should().Be(pesos);
        avaliacao.Media.Valor.Should().Be(soma / pesos);
    }

    [Fact]
    public void ApurarAsLinhasEmConflito_InscricaoSemOferta_RetornaVazio()
    {
        ApuracaoDaNotaDoEnem.ApurarAsLinhasEmConflito(Cruzamento(Areas(100m)), [Inscrito()], Grupos, Quadro).Should().BeEmpty();
    }

    [Fact]
    public void ApurarAsLinhasEmConflito_LinhaSemCincoAreas_Lanca()
    {
        Action apurar = () => ApuracaoDaNotaDoEnem.ApurarAsLinhasEmConflito(Cruzamento(Areas(100m)[..4]), [Inscrito(Primeira)], Grupos, Quadro);
        apurar.Should().Throw<InvalidOperationException>();
    }
}
