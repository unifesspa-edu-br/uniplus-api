namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.ApoioDoMinimoDeBancas;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;

public sealed class MinimoPorModalidadeTests
{
    private static BancaDaEtapa Banca(string chave, bool exige = true) =>
        BancasDeTeste.DaEtapa(TipoDeBanca.Heteroidentificacao, ChaveLocal.Criar(chave).Value, exige);

    private static IReadOnlyList<FieldError> Faltas(string[]? primeira, string[]? segunda, bool segundaExige = true)
    {
        BancaDaEtapa a = Banca("primeira");
        BancaDaEtapa b = Banca("segunda", segundaExige);
        return ConferenciaDasBancas.ConferirMinimoDeBancasPorTipo(
            Fases(new ModeloDeFase("AVALIACAO", 1)), Etapas(EtapaNaFase("AVALIACAO") with { Bancas = [a, b] }),
            new([]), new([Filtro(a.Chave, primeira), Filtro(b.Chave, segunda)]));
    }

    [Fact]
    public void CompetenciasDisjuntas_RecusaCadaBanca() =>
        Faltas(["AC"], ["PCD"]).Select(static falta => falta.Field).Should().Equal("etapas[0].bancas[0]", "etapas[0].bancas[1]");

    [Fact]
    public void MesmaCompetenciaEmOrdemDiferente_CopiaSemExigenciaConta() =>
        Faltas(["AC", "PCD"], ["PCD", "AC"], false).Should().BeEmpty();

    [Fact]
    public void DuasOmissoes_NaoComprovamFalta() => Faltas(null, null).Should().BeEmpty();

    [Fact]
    public void CompetenciaConhecidaEIndeterminada_NaoComprovamFalta() => Faltas(["AC"], null).Should().BeEmpty();

    [Fact]
    public void Fase_CompetenciaConhecidaEIndeterminada_NaoComprovamFalta() => FaltasDaFase(["AC"], null).Should().BeEmpty();

    [Fact]
    public void ListaVazia_NaoCompletaOMinimo() =>
        Faltas(["AC"], []).Select(static falta => falta.Field).Should().Equal("etapas[0].bancas[0]");

    [Fact]
    public void DuasListasVazias_NaoFormamCompetencia() => Faltas([], []).Should().BeEmpty();
    private static BancaRequerida BancaDaFase(string chave, bool exige = true) =>
        BancasDeTeste.DaFase(TipoDeBanca.Heteroidentificacao, ChaveLocal.Criar(chave).Value, exige, []);

    private static IReadOnlyList<FieldError> FaltasDaFase(string[]? primeira, string[]? segunda, bool segundaExige = true)
    {
        BancaRequerida a = BancaDaFase("primeira");
        BancaRequerida b = BancaDaFase("segunda", segundaExige);
        return ConferenciaDasBancas.ConferirMinimoDeBancasPorTipo(
            Fases(new ModeloDeFase("AVALIACAO", 1) with { Bancas = [a, b] }), Etapas(),
            new([Filtro(a.Chave, primeira), Filtro(b.Chave, segunda)]), new([]));
    }

    [Fact]
    public void Fase_CompetenciasDisjuntas_RecusaCadaBanca() =>
        FaltasDaFase(["AC"], ["PCD"]).Select(static falta => falta.Field).Should().Equal("fases[0].bancasRequeridas[0]", "fases[0].bancasRequeridas[1]");

    [Fact]
    public void Fase_MesmaCompetenciaEmOrdemDiferente_CopiaSemExigenciaConta() =>
        FaltasDaFase(["AC", "PCD"], ["PCD", "AC"], false).Should().BeEmpty();

    [Fact]
    public void Fase_OmissaoEListaVazia_NaoComprovaFalta() => FaltasDaFase(null, []).Should().BeEmpty();

    [Fact]
    public void Fase_DuasOmissoes_NaoComprovamFalta() => FaltasDaFase(null, null).Should().BeEmpty();
}
