namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;

/// <summary>
/// A linha do INEP que o edital elimina no curso segue para o cálculo como avaliação apurada: ela só não concorre porque o cálculo
/// também a elimina. Aqui a mesma linha passa pelos dois, com a mesma configuração.
/// </summary>
public sealed class EliminacaoIgualNaLinhaENoCalculoTests
{
    private const int Ano = 2025;
    private static readonly Guid Curso = Guid.NewGuid();
    private static readonly MediaPonderada Media = new(600m, 1m);

    [Theory(DisplayName = "Corte em área do ENEM")]
    [InlineData(399.9, true)]
    [InlineData(400, false)]
    public void Corte_MesmoResultado(double redacao, bool eliminada) =>
        DeveCoincidir(Corte, eliminada, Media, ComRedacao((decimal)redacao));

    [Theory(DisplayName = "Zero em área do ENEM: elimina a nota zero de quem esteve presente, e não a ausência")]
    [InlineData(SituacaoDaProvaNoEnem.Presente, true)]
    [InlineData(SituacaoDaProvaNoEnem.Ausente, false)]
    public void Zero_MesmoResultado(SituacaoDaProvaNoEnem situacao, bool eliminada) =>
        DeveCoincidir(Eliminacao(new ParametrosEliminacaoPorZeroEmAreaDoEnem()), eliminada, Media, ComRedacao(0m, situacao));

    [Theory(DisplayName = "Falta em dia de prova do ENEM")]
    [InlineData(SituacaoDaProvaNoEnem.Ausente, true)]
    [InlineData(SituacaoDaProvaNoEnem.Presente, false)]
    public void Falta_MesmoResultado(SituacaoDaProvaNoEnem situacao, bool eliminada) =>
        DeveCoincidir(Falta, eliminada, Media, ComRedacao(0m, situacao));

    [Theory(DisplayName = "Nota mínima na etapa: a média é cortada na precisão do edital, e não arredondada, antes de comparar com 500")]
    [InlineData(1499.985, true)]
    [InlineData(1500, false)]
    [InlineData(1500.01, false)]
    public void NotaMinima_MesmoResultado(double soma, bool eliminada) =>
        DeveCoincidir(Eliminacao(new ParametrosEliminacaoPorNotaMinimaNaEtapa(EtapaDoEnem.Id, 500m)), eliminada, new((decimal)soma, 3m), ComRedacao(600m));

    private static void DeveCoincidir(RegraEliminacao regra, bool eliminada, MediaPonderada media, NotaDoConflito[] notas)
    {
        AvaliacaoDeclarada avaliacao = Avaliacao(regra);
        VagasDeclaradas vagas = OfertasDeTeste.Vagas(new Linha("AC", 1));

        EliminadaNaLinha(Configuracao(avaliacao, vagas), media, notas).Should().Be(eliminada, "é o que a apuração das linhas conclui");
        EliminadaNoCalculo(RegrasDaClassificacaoDoProcesso.Da(avaliacao, vagas), media, notas).Should().Be(eliminada, "é o que o cálculo conclui");
    }

    private static bool EliminadaNaLinha(ConfiguracaoPublicada configuracao, MediaPonderada media, NotaDoConflito[] notas)
    {
        LinhaDoConflito linha = new(Guid.NewGuid(), 1, "1", notas, [new(Curso, "A", media.SomaPonderada, media.SomaDosPesos)]);
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [Curso], [linha], []);
        return LinhasQueConcorremNoCurso.De(configuracao, EtapaDoEnem.Id, Ano).Apurar(conflito, Curso).Single().Eliminada;
    }

    private static bool EliminadaNoCalculo(RegrasDaClassificacaoDoProcesso regras, MediaPonderada media, NotaDoConflito[] notas)
    {
        EdicaoDoEnemNaOferta edicao = new(EdicaoDoEnemDaNota.De($"{Ano}"), EvidenciaDoRetornoDoInep.ComResultado(Ano), media,
            [.. notas.Select(static nota => new AreaDaAvaliacao(nota.AreaCodigo, nota.Nota, nota.Situacao))]);
        return !EscolhaDaEdicaoDoEnem.Escolher(regras.Escolha, [edicao], acrescimo: null).Comparadas.Single().Valida;
    }

    private static NotaDoConflito[] ComRedacao(decimal redacao, SituacaoDaProvaNoEnem situacao = SituacaoDaProvaNoEnem.Presente) =>
        [.. AreaDoEnem.Todas.Select(area => area == AreaDoEnem.Redacao ? new NotaDoConflito(area, redacao, situacao) : new(area, 600m, SituacaoDaProvaNoEnem.Presente))];
}
