namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class GeracaoDeEnvioAoInepPartesTests
{
    [Theory]
    [InlineData(1000, 1)]
    [InlineData(1001, 2)]
    [InlineData(2000, 2)]
    [InlineData(2001, 3)]
    public void DividirEmPartes_QuantidadeDeInscricoes_DistribuiEmPartesOrdenadas(int quantidade, int totalDePartes)
    {
        Guid[] inscricoes = CriarIds(quantidade);
        GeracaoDeEnvioAoInep geracao = CriarGeracao(quantidade);
        geracao.DividirEmPartes(inscricoes);
        IReadOnlyList<InscricaoNaParteDoEnvio> partes = geracao.InscricoesNasPartes;
        partes.Should().HaveCount(quantidade);
        partes.Select(static inscricao => inscricao.NumeroDaParte).Distinct().Should().HaveCount(totalDePartes);
        for (int indice = 0; indice < quantidade; indice++)
        {
            InscricaoNaParteDoEnvio inscricao = partes[indice];
            inscricao.InscricaoId.Should().Be(inscricoes[indice]);
            inscricao.GeracaoDeEnvioId.Should().Be(geracao.Id);
            inscricao.NumeroDaParte.Should().Be((indice / 1000) + 1);
        }
    }

    [Theory]
    [InlineData(1000, 1, 1000)]
    [InlineData(1001, 2, 1)]
    public void Partes_EnvioDividido_InformaNumerosEQuantidades(int quantidade, int totalDePartes, int quantidadeDaUltimaParte)
    {
        GeracaoDeEnvioAoInep geracao = CriarGeracao(quantidade);
        geracao.DividirEmPartes(CriarIds(quantidade));
        geracao.TotalDePartes.Should().Be(totalDePartes);
        geracao.Partes.Should().HaveCount(totalDePartes);
        geracao.Partes[0].Should().Be(new ParteDoEnvio(1, 1000));
        geracao.Partes[^1].Should().Be(new ParteDoEnvio(totalDePartes, quantidadeDaUltimaParte));
    }

    [Fact]
    public void Partes_EnvioNuncaDividido_EstaVaziaEInformaTotalZero()
    {
        GeracaoDeEnvioAoInep geracao = CriarGeracao(1);
        geracao.Partes.Should().BeEmpty();
        geracao.TotalDePartes.Should().Be(0);
    }

    [Fact]
    public void InscricoesNasPartes_EnvioNuncaDividido_EstaVazia() =>
        CriarGeracao(1).InscricoesNasPartes.Should().BeEmpty();

    [Fact]
    public void DividirEmPartes_ListaNula_Recusa() =>
        ((Action)(() => CriarGeracao(1).DividirEmPartes(null!))).Should().Throw<ArgumentException>();

    [Fact]
    public void DividirEmPartes_ListaVazia_Recusa() =>
        ((Action)(() => CriarGeracao(0).DividirEmPartes([]))).Should().Throw<ArgumentException>();

    [Fact]
    public void DividirEmPartes_IdentificadorVazio_Recusa() =>
        ((Action)(() => CriarGeracao(1).DividirEmPartes([Guid.Empty]))).Should().Throw<ArgumentException>();

    [Fact]
    public void DividirEmPartes_IdentificadoresForaDeOrdem_Recusa() =>
        ((Action)(() => CriarGeracao(2).DividirEmPartes([Id(2), Id(1)]))).Should().Throw<ArgumentException>();

    [Fact]
    public void DividirEmPartes_IdentificadoresRepetidos_Recusa() =>
        ((Action)(() => CriarGeracao(2).DividirEmPartes([Id(1), Id(1)]))).Should().Throw<ArgumentException>();

    [Fact]
    public void DividirEmPartes_QuantidadeDiferenteDoTotal_Recusa() =>
        ((Action)(() => CriarGeracao(2).DividirEmPartes([Id(1)]))).Should().Throw<ArgumentException>();

    [Fact]
    public void DividirEmPartes_EnvioJaDividido_Recusa()
    {
        GeracaoDeEnvioAoInep geracao = CriarGeracao(1);
        geracao.DividirEmPartes([Id(1)]);
        ((Action)(() => geracao.DividirEmPartes([Id(1)]))).Should().Throw<InvalidOperationException>();
    }

    private static GeracaoDeEnvioAoInep CriarGeracao(int total) => GeracaoDeEnvioAoInep.Registrar(
        new EdicaoDoEnemDaEtapa(Id(1), Id(2), "2026"), "codigo", "v1", new string('a', 64),
        new AutoriaDoRegistro("conta-ficticia", null, DateTimeOffset.UnixEpoch), total);

    private static Guid[] CriarIds(int quantidade) => [.. Enumerable.Range(1, quantidade).Select(Id)];

    private static Guid Id(int valor) => Guid.Parse($"00000000-0000-0000-0000-{valor:x12}");
}
