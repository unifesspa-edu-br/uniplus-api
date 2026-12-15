namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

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

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;

public sealed class MinimoPorModalidadeTests
{
    private static BancaDaEtapa Banca(string chave, bool exige = true) => BancaDaEtapa.Criar(
        ChaveLocal.Criar(chave).Value,
        TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.Heteroidentificacao, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: exige), BancasDeTeste.Regra());

    private static ConferenciaDaBancaDeclarada Filtro(BancaDaEtapa banca, string[]? codigos) => new(
        banca.Chave, codigos is null ? null : [.. codigos.Select(static codigo => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.CreateVersion7()))], []);

    private static IReadOnlyList<FieldError> Faltas(string[]? primeira, string[]? segunda, bool segundaExige = true)
    {
        BancaDaEtapa a = Banca("primeira");
        BancaDaEtapa b = Banca("segunda", segundaExige);
        return ConferenciaDasBancas.ConferirMinimoDeBancasPorTipo(
            Fases(new ModeloDeFase("AVALIACAO", 1)), Etapas(EtapaNaFase("AVALIACAO") with { Bancas = [a, b] }),
            new([]), new([Filtro(a, primeira), Filtro(b, segunda)]));
    }

    [Fact]
    public void CompetenciasDisjuntas_RecusaCadaBanca() =>
        Faltas(["AC"], ["PCD"]).Select(static falta => falta.Field).Should().Equal("etapas[0].bancas[0]", "etapas[0].bancas[1]");

    [Fact]
    public void MesmaCompetenciaEmOrdemDiferente_CopiaSemExigenciaConta() =>
        Faltas(["AC", "PCD"], ["PCD", "AC"], false).Should().BeEmpty();

    [Fact]
    public void DuasOmissoes_CumpremOMinimo() => Faltas(null, null).Should().BeEmpty();

    [Fact]
    public void ListaVazia_NaoCompletaOMinimo() =>
        Faltas(["AC"], []).Select(static falta => falta.Field).Should().Equal("etapas[0].bancas[0]");

    [Fact]
    public void DuasListasVazias_NaoFormamCompetencia() => Faltas([], []).Should().BeEmpty();
    private static BancaRequerida BancaDaFase(string chave, bool exige = true) => BancaRequerida.Criar(
        ChaveLocal.Criar(chave).Value,
        TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.Heteroidentificacao, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: exige),
        [], BancasDeTeste.Regra());

    private static ConferenciaDaBancaDeclarada Filtro(BancaRequerida banca, string[]? codigos) => new(
        banca.Chave, codigos is null ? null : [.. codigos.Select(static codigo => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.CreateVersion7()))], []);

    private static IReadOnlyList<FieldError> FaltasDaFase(string[]? primeira, string[]? segunda, bool segundaExige = true)
    {
        BancaRequerida a = BancaDaFase("primeira");
        BancaRequerida b = BancaDaFase("segunda", segundaExige);
        return ConferenciaDasBancas.ConferirMinimoDeBancasPorTipo(
            Fases(new ModeloDeFase("AVALIACAO", 1) with { Bancas = [a, b] }), Etapas(),
            new([Filtro(a, primeira), Filtro(b, segunda)]), new([]));
    }

    [Fact]
    public void Fase_CompetenciasDisjuntas_RecusaCadaBanca() =>
        FaltasDaFase(["AC"], ["PCD"]).Select(static falta => falta.Field).Should().Equal("fases[0].bancasRequeridas[0]", "fases[0].bancasRequeridas[1]");

    [Fact]
    public void Fase_MesmaCompetenciaEmOrdemDiferente_CopiaSemExigenciaConta() =>
        FaltasDaFase(["AC", "PCD"], ["PCD", "AC"], false).Should().BeEmpty();

    [Fact]
    public void Fase_OmissaoEListaVazia() => FaltasDaFase(null, []).Should().ContainSingle();

    [Fact]
    public void Fase_DuasOmissoes_CumpremOMinimo() => FaltasDaFase(null, null).Should().BeEmpty();
}
