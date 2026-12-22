namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.NotaDaOferta;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class EdicaoDoEnemNaOfertaTests
{
    private static readonly EdicaoDoEnemDaNota Edicao = EdicaoDoEnemDaNota.De("2025");
    private static readonly MediaPonderada Media = new(700m, 1m);
    private static readonly AreaDaAvaliacao[] Areas =
        [.. AreaDoEnem.Todas.Select(static area => new AreaDaAvaliacao(area, 700m, SituacaoDaProvaNoEnem.Presente))];

    public static TheoryData<string, EvidenciaDoRetornoDoInep> ConsultasSemConclusao => new()
    {
        { nameof(EvidenciaDoRetornoDoInep.EdicaoNaoIndicada), EvidenciaDoRetornoDoInep.EdicaoNaoIndicada(2025) },
        { nameof(EvidenciaDoRetornoDoInep.InscricoesAindaAbertas), EvidenciaDoRetornoDoInep.InscricoesAindaAbertas(2025) },
        { nameof(EvidenciaDoRetornoDoInep.InscricaoForaDoUltimoEnvio), EvidenciaDoRetornoDoInep.InscricaoForaDoUltimoEnvio(2025) },
        { nameof(EvidenciaDoRetornoDoInep.ConsultaIncompleta), EvidenciaDoRetornoDoInep.ConsultaIncompleta(2025, 1, 2) },
        { nameof(EvidenciaDoRetornoDoInep.ConsultaAindaNaoGerada), EvidenciaDoRetornoDoInep.ConsultaAindaNaoGerada(2025) },
        { nameof(EvidenciaDoRetornoDoInep.ConflitoPendente), EvidenciaDoRetornoDoInep.ConflitoPendente(2025) },
    };

    [Theory(DisplayName = "A consulta ao INEP sem conclusão não entra no cálculo, nem com nota gravada")]
    [MemberData(nameof(ConsultasSemConclusao))]
    public void Criar_ConsultaSemConclusao_LancaExcecao(string forma, EvidenciaDoRetornoDoInep retorno)
    {
        Action criar = () => _ = new EdicaoDoEnemNaOferta(Edicao, retorno, Media, Areas);
        criar.Should().Throw<ArgumentException>().WithMessage($"*{forma}*");
    }

    [Fact(DisplayName = "Sem resultado no retorno vigente, a nota de importação anterior é descartada")]
    public void Criar_SemResultado_DescartaANotaAnterior()
    {
        EdicaoDoEnemNaOferta edicao = new(Edicao, EvidenciaDoRetornoDoInep.SemResultado(2025), Media, Areas);
        edicao.Media.Should().BeNull();
        edicao.Areas.Should().BeEmpty();
    }

    [Fact]
    public void Criar_ListaDeOrigemAlteradaDepois_MantemAsCincoAreas()
    {
        List<AreaDaAvaliacao> origem = [.. Areas];
        EdicaoDoEnemNaOferta edicao = new(Edicao, EvidenciaDoRetornoDoInep.ComResultado(2025), Media, origem);
        origem.Clear();
        edicao.Areas.Should().Equal(Areas);
    }

    [Fact]
    public void Criar_ComResultadoSemMedia_LancaExcecao()
    {
        Action criar = () => _ = new EdicaoDoEnemNaOferta(Edicao, EvidenciaDoRetornoDoInep.ComResultado(2025), null, Areas);
        criar.Should().Throw<ArgumentException>();
    }

    public static TheoryData<AreaDaAvaliacao[]> AreasIncompletas => new()
    {
        Array.Empty<AreaDaAvaliacao>(),
        Areas[1..],
        new[] { Areas[1], Areas[1], Areas[2], Areas[3], Areas[4] },
    };

    [Theory(DisplayName = "A edição com resultado precisa da nota de cada uma das cinco áreas")]
    [MemberData(nameof(AreasIncompletas))]
    public void Criar_ComResultadoSemAlgumaArea_LancaExcecao(AreaDaAvaliacao[] areas)
    {
        Action criar = () => _ = new EdicaoDoEnemNaOferta(Edicao, EvidenciaDoRetornoDoInep.ComResultado(2025), Media, areas);
        criar.Should().Throw<ArgumentException>().WithMessage("*cinco áreas*");
    }

    [Fact]
    public void Criar_EvidenciaDeOutraEdicao_LancaExcecao()
    {
        Action criar = () => _ = new EdicaoDoEnemNaOferta(Edicao, EvidenciaDoRetornoDoInep.ComResultado(2024), Media, Areas);
        criar.Should().Throw<ArgumentException>().WithMessage("*outra edição*");
    }
}
