namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ReapuracaoDaNotaDoEnemTests
{
    private static readonly IReadOnlyList<PesoDaArea> Pesos = [.. AreaDoEnem.Todas.Select(a => new PesoDaArea(a, 1m))];
    private static readonly AreaDaAvaliacao[] Originais = [.. AreaDoEnem.Todas.Select(a => new AreaDaAvaliacao(a, 500m, SituacaoDaProvaNoEnem.Presente))];

    private static AvaliacaoVigente Avaliacao(IReadOnlyList<AreaDaAvaliacao> areas) =>
        new(Guid.Empty, Guid.Empty, "GRUPO", new EdicaoDoEnemDaNota("2024", 2024), SituacaoDaAvaliacao.Apurada, new MediaPonderada(2500m, 5m), areas);

    [Fact]
    public void RegistrarPorDecisaoDeRecurso_ReapuracaoCompleta_GuardaNotaEAreas()
    {
        ResultadoDaReapuracaoDoEnem resultado = ReapuracaoDaNotaDoEnem.Apurar(null, null, Originais, Pesos, false);
        Guid decisao = Guid.NewGuid(), inscricao = Guid.NewGuid(), etapa = Guid.NewGuid(), oferta = Guid.NewGuid();
        AvaliacaoDaEtapa avaliacao = AvaliacaoDaEtapa.RegistrarPorDecisaoDeRecurso(decisao, "2024", inscricao, etapa, oferta, "GRUPO", resultado);
        avaliacao.LoteId.Should().BeNull();
        avaliacao.DecisaoId.Should().Be(decisao);
        avaliacao.EdicaoCodigo.Should().Be("2024");
        avaliacao.Nota.Should().Be(500m);
        avaliacao.SomaPonderada.Should().Be(2500m);
        avaliacao.SomaDosPesos.Should().Be(5m);
        AvaliacaoDaEtapa.LerAreasDaReapuracao(avaliacao.AreasDaReapuracao!).Should().Equal(Originais);
    }

    [Fact]
    public void RegistrarPorDecisaoDeRecurso_AreasApuradas_GravaELêFormatoEstavel()
    {
        ResultadoDaReapuracaoDoEnem resultado = ReapuracaoDaNotaDoEnem.Apurar(null, null, Originais, Pesos, false);
        AvaliacaoDaEtapa avaliacao = AvaliacaoDaEtapa.RegistrarPorDecisaoDeRecurso(Guid.NewGuid(), "2024", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "GRUPO", resultado);
        avaliacao.AreasDaReapuracao.Should().Be("[{\"areaCodigo\":\"REDACAO\",\"nota\":500,\"situacao\":\"PRESENTE\"},{\"areaCodigo\":\"CIENCIAS_DA_NATUREZA\",\"nota\":500,\"situacao\":\"PRESENTE\"},{\"areaCodigo\":\"CIENCIAS_HUMANAS\",\"nota\":500,\"situacao\":\"PRESENTE\"},{\"areaCodigo\":\"LINGUAGENS\",\"nota\":500,\"situacao\":\"PRESENTE\"},{\"areaCodigo\":\"MATEMATICA\",\"nota\":500,\"situacao\":\"PRESENTE\"}]");
        AvaliacaoDaEtapa.LerAreasDaReapuracao(avaliacao.AreasDaReapuracao!).Should().Equal(Originais);
    }

    [Fact]
    public void Apurar_VariosRecursos_UsaMaiorNotaEConservaOutrasAreas()
    {
        AvaliacaoVigente original = Avaliacao(Originais);
        AreaDaAvaliacao[] notas = [Originais[0] with { Nota = 600.1234m }, Originais[0] with { Nota = 700.1234m }];
        ResultadoDaReapuracaoDoEnem resultado = ReapuracaoDaNotaDoEnem.Apurar(original, original, notas, Pesos, false);
        resultado.Situacao.Should().Be(SituacaoDaReapuracaoDoEnem.Apurada);
        resultado.Areas[0].Nota.Should().Be(700.1234m);
        resultado.Areas.Skip(1).Should().Equal(Originais.Skip(1));
        resultado.Media!.SomaPonderada.Should().Be(2700.1234m);
        resultado.Media.SomaDosPesos.Should().Be(5m);
    }

    [Fact]
    public void Apurar_RecursoMenorQueOutroMasMaiorQuePreliminar_ComparaComPreliminar()
    {
        AvaliacaoVigente original = Avaliacao(Originais);
        AreaDaAvaliacao[] notas = [Originais[0] with { Nota = 700m }, Originais[0] with { Nota = 600m }];
        ResultadoDaReapuracaoDoEnem resultado = ReapuracaoDaNotaDoEnem.Apurar(original, original, notas, Pesos, false);
        resultado.Areas[0].Nota.Should().Be(700m);
    }

    [Fact]
    public void Apurar_AvaliacaoVigenteComRecursoMaior_MantemMaiorNota()
    {
        AvaliacaoVigente original = Avaliacao(Originais);
        AreaDaAvaliacao[] areas = [.. Originais];
        areas[0] = areas[0] with { Nota = 700m };
        AvaliacaoVigente vigente = original with { Areas = areas };
        ResultadoDaReapuracaoDoEnem resultado = ReapuracaoDaNotaDoEnem.Apurar(original, vigente, [areas[0] with { Nota = 600m }], Pesos, false);
        resultado.Situacao.Should().Be(SituacaoDaReapuracaoDoEnem.SemMudanca);
    }

    [Fact]
    public void Apurar_PesosDiferentes_UsaPesosDaOferta()
    {
        PesoDaArea[] pesos = [.. AreaDoEnem.Todas.Select((a, i) => new PesoDaArea(a, i == 0 ? 2m : 1m))];
        AreaDaAvaliacao[] areas = [.. Originais];
        areas[0] = areas[0] with { Nota = 800m };
        ResultadoDaReapuracaoDoEnem resultado = ReapuracaoDaNotaDoEnem.Apurar(null, null, areas, pesos, false);
        resultado.Media!.SomaPonderada.Should().Be(3600m);
        resultado.Media.SomaDosPesos.Should().Be(6m);
    }

    [Fact]
    public void Apurar_SituacaoMelhora_ComNotaMenor_AplicaCorrecao()
    {
        AreaDaAvaliacao[] areas = [.. Originais];
        areas[0] = areas[0] with { Situacao = SituacaoDaProvaNoEnem.Ausente };
        AvaliacaoVigente original = Avaliacao(areas);
        ResultadoDaReapuracaoDoEnem resultado = ReapuracaoDaNotaDoEnem.Apurar(original, original, [areas[0] with { Nota = 400m, Situacao = SituacaoDaProvaNoEnem.Presente }], Pesos, false);
        resultado.Areas[0].Nota.Should().Be(400m);
        resultado.Areas[0].Situacao.Should().Be(SituacaoDaProvaNoEnem.Presente);
    }

    [Fact]
    public void Apurar_SemMelhora_MantemAvaliacao()
    {
        AvaliacaoVigente original = Avaliacao(Originais);
        ResultadoDaReapuracaoDoEnem resultado = ReapuracaoDaNotaDoEnem.Apurar(original, original, [Originais[0] with { Nota = 499m }], Pesos, false);
        resultado.Situacao.Should().Be(SituacaoDaReapuracaoDoEnem.SemMudanca);
        resultado.Media.Should().BeNull();
    }

    [Fact]
    public void Apurar_SemAvaliacaoECincoAreas_ApuraSemInventarZero()
    {
        ResultadoDaReapuracaoDoEnem resultado = ReapuracaoDaNotaDoEnem.Apurar(null, null, Originais, Pesos, false);
        resultado.Situacao.Should().Be(SituacaoDaReapuracaoDoEnem.Apurada);
        resultado.Areas.Should().Equal(Originais);
        resultado.Media!.Valor.Should().Be(500m);
    }

    [Fact]
    public void Apurar_SemAvaliacaoEAreaFaltante_NaoApura()
    {
        ResultadoDaReapuracaoDoEnem resultado = ReapuracaoDaNotaDoEnem.Apurar(null, null, Originais[..4], Pesos, false);
        resultado.Situacao.Should().Be(SituacaoDaReapuracaoDoEnem.SemMudanca);
        resultado.Media.Should().BeNull();
    }

    [Fact]
    public void Apurar_TodasAsLinhasEliminadas_Recusa()
    {
        ResultadoDaReapuracaoDoEnem resultado = ReapuracaoDaNotaDoEnem.Apurar(null, null, Originais, Pesos, true);
        resultado.Situacao.Should().Be(SituacaoDaReapuracaoDoEnem.TodasAsLinhasEliminadasNoCurso);
        resultado.Areas.Should().BeEmpty();
    }

    [Fact]
    public void Apurar_NotaComCincoCasas_RecusaEntrada()
    {
        Action apurar = () => ReapuracaoDaNotaDoEnem.Apurar(null, null, [Originais[0] with { Nota = 500.12345m }], Pesos, false);
        apurar.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ToString_ResultadoApurado_NaoExibeNotasNemSituacoesDasAreas()
    {
        ResultadoDaReapuracaoDoEnem resultado = ReapuracaoDaNotaDoEnem.Apurar(null, null, Originais, Pesos, false);
        resultado.ToString().Should().Be(nameof(ResultadoDaReapuracaoDoEnem));
    }
}
