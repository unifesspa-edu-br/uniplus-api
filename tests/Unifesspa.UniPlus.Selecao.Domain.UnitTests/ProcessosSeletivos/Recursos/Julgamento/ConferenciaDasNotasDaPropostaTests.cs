namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using System.Globalization;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento.JulgamentoDeRecursoErrorCodes;

public sealed class ConferenciaDasNotasDaPropostaTests
{
    private static readonly IReadOnlyList<EdicaoDoEnemDaNota> Indicadas = [EdicaoDoEnemDaNota.De("2024"), EdicaoDoEnemDaNota.De("2025")];

    private static NotaInformadaNaProposta Nota(string? edicao = "2025", string? area = AreaDoEnem.Matematica, decimal? valor = 700,
        SituacaoDaProvaNoEnem? situacao = SituacaoDaProvaNoEnem.Presente) => new(edicao, area, valor, situacao);

    private static readonly NotaInformadaNaProposta[] NotasComCadaErro =
    [
        Nota(),
        Nota(valor: 10, situacao: SituacaoDaProvaNoEnem.Ausente),
        Nota(valor: 1001, situacao: null),
        Nota(edicao: "2023", area: "FILOSOFIA"),
        Nota(edicao: null, area: null, valor: null, situacao: null),
    ];

    private static IEnumerable<(string? Campo, string Codigo)> Conferir(params NotaInformadaNaProposta[] notas) =>
        ConferenciaDasNotasDaProposta.Recusas(TipoMotivoDeDecisao.Classificacao, notas, Indicadas)
            .Select(recusa => (recusa.Field, recusa.Error.Code));

    [Fact]
    public void Recusas_SemNota_NaoHaNenhuma() => Conferir().Should().BeEmpty();

    [Fact]
    public void Recusas_UmaNotaDeCadaAreaEmCadaEdicao_NaoHaNenhuma() =>
        Conferir([.. Indicadas.SelectMany(edicao => AreaDoEnem.Todas.Select(area => Nota(edicao.Codigo, area)))]).Should().BeEmpty();

    [Theory]
    [InlineData("0")]
    [InlineData("1000")]
    [InlineData("0.001")]
    [InlineData("960.0000")]
    public void Recusas_NotaNosLimites_Aceita(string valor) =>
        Conferir(Nota(valor: decimal.Parse(valor, CultureInfo.InvariantCulture))).Should().BeEmpty();

    [Theory]
    [InlineData(null)]
    [InlineData("-0.001")]
    [InlineData("1000.001")]
    [InlineData("960.0001")]
    public void Recusas_NotaAusenteForaDaFaixaOuComQuatroCasas_Recusa(string? valor) =>
        Conferir(Nota(valor: valor is null ? null : decimal.Parse(valor, CultureInfo.InvariantCulture)))
            .Should().Equal(("notas[0].nota", Codigos.NotaInvalida));

    [Theory]
    [InlineData(null)]
    [InlineData("2023")]
    [InlineData(" 2025")]
    public void Recusas_EdicaoNaoIndicada_Recusa(string? edicao) =>
        Conferir(Nota(edicao: edicao)).Should().Equal(("notas[0].edicaoCodigo", Codigos.NotaDeEdicaoNaoIndicada));

    [Theory]
    [InlineData(null)]
    [InlineData("matematica")]
    [InlineData("FILOSOFIA")]
    public void Recusas_AreaForaDasCinco_Recusa(string? area) =>
        Conferir(Nota(area: area)).Should().Equal(("notas[0].areaCodigo", Codigos.NotaDeAreaInvalida));

    [Theory]
    [InlineData(null)]
    [InlineData((SituacaoDaProvaNoEnem)0)]
    public void Recusas_SituacaoNaoInformadaOuInexistente_Recusa(SituacaoDaProvaNoEnem? situacao) =>
        Conferir(Nota(situacao: situacao)).Should().Equal(("notas[0].situacao", Codigos.NotaComSituacaoInvalida));

    [Fact]
    public void Recusas_ProvaAusenteComNotaZero_Aceita() =>
        Conferir(Nota(valor: 0, situacao: SituacaoDaProvaNoEnem.Ausente)).Should().BeEmpty();

    [Fact]
    public void Recusas_ProvaAusenteComNotaMaiorQueZero_Recusa() =>
        Conferir(Nota(valor: 0.001m, situacao: SituacaoDaProvaNoEnem.Ausente))
            .Should().Equal(("notas[0].nota", Codigos.NotaDeProvaAusente));

    [Fact]
    public void Recusas_ProvaAusenteComNotaInvalida_RecusaSoANota() =>
        Conferir(Nota(valor: 1001, situacao: SituacaoDaProvaNoEnem.Ausente)).Should().Equal(("notas[0].nota", Codigos.NotaInvalida));

    [Fact]
    public void Recusas_MesmaEdicaoEArea_RecusaDaSegundaEmDiante() =>
        Conferir(Nota(), Nota(valor: 1001), Nota()).Should().Equal(
            ("notas[1].nota", Codigos.NotaInvalida), ("notas[1]", Codigos.NotaRepetida), ("notas[2]", Codigos.NotaRepetida));

    [Fact]
    public void Recusas_RepeticaoDeEdicaoOuAreaRecusada_NaoContaComoRepetida() =>
        Conferir(Nota(edicao: "2023"), Nota(edicao: "2023"), Nota(area: null), Nota(area: null)).Select(recusa => recusa.Codigo)
            .Should().NotContain(Codigos.NotaRepetida).And.HaveCount(4);

    [Fact]
    public void Recusas_TodasAsDaNota_SaemPorRegraEDepoisPelaPosicao() =>
        Conferir(NotasComCadaErro).Should().Equal(
                ("notas[3].edicaoCodigo", Codigos.NotaDeEdicaoNaoIndicada),
                ("notas[4].edicaoCodigo", Codigos.NotaDeEdicaoNaoIndicada),
                ("notas[3].areaCodigo", Codigos.NotaDeAreaInvalida),
                ("notas[4].areaCodigo", Codigos.NotaDeAreaInvalida),
                ("notas[2].nota", Codigos.NotaInvalida),
                ("notas[4].nota", Codigos.NotaInvalida),
                ("notas[2].situacao", Codigos.NotaComSituacaoInvalida),
                ("notas[4].situacao", Codigos.NotaComSituacaoInvalida),
                ("notas[1].nota", Codigos.NotaDeProvaAusente),
                ("notas[1]", Codigos.NotaRepetida),
                ("notas[2]", Codigos.NotaRepetida));

    [Theory]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental)]
    [InlineData(TipoMotivoDeDecisao.HomologacaoDasInscricoes)]
    public void Recusas_NotaEmOutroTipoDeRecurso_RecusaSoOTipo(TipoMotivoDeDecisao tipo) =>
        ConferenciaDasNotasDaProposta.Recusas(tipo, [Nota(edicao: null, valor: 1001), Nota()], Indicadas)
            .Select(recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(("notas", Codigos.PropostaNaoAceitaNota));

    [Fact]
    public void Recusas_OutroTipoDeRecursoSemNota_NaoHaNenhuma() =>
        ConferenciaDasNotasDaProposta.Recusas(TipoMotivoDeDecisao.AnaliseDocumental, [], []).Should().BeEmpty();
}
