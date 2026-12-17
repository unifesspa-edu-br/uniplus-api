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
    public void Registrar_QuantidadeDeInscricoes_DistribuiEmPartesOrdenadas(int quantidade, int totalDePartes)
    {
        Guid[] inscricoes = CriarIds(quantidade);
        GeracaoDeEnvioAoInep geracao = CriarGeracao(inscricoes);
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
        GeracaoDeEnvioAoInep geracao = CriarGeracao(CriarIds(quantidade));
        geracao.TotalDePartes.Should().Be(totalDePartes);
        geracao.Partes.Should().HaveCount(totalDePartes);
        geracao.Partes[0].Should().Be(new ParteDoEnvio(1, 1000));
        geracao.Partes[^1].Should().Be(new ParteDoEnvio(totalDePartes, quantidadeDaUltimaParte));
    }

    [Fact]
    public void Registrar_IdentificadoresForaDeOrdem_OrdenaEContaInscricoes()
    {
        GeracaoDeEnvioAoInep geracao = CriarGeracao([Id(2), Id(1)]);
        geracao.InscricaoIdsDaParte(1).Should().Equal(Id(1), Id(2));
        geracao.TotalDeCpfs.Should().Be(2);
    }

    [Fact]
    public void Registrar_ListaNula_Recusa() =>
        ((Action)(() => CriarGeracao(null!))).Should().Throw<ArgumentNullException>();

    [Fact]
    public void Registrar_ListaVazia_Recusa() =>
        ((Action)(() => CriarGeracao([]))).Should().Throw<ArgumentException>();

    [Fact]
    public void Registrar_IdentificadorVazio_Recusa() =>
        ((Action)(() => CriarGeracao([Guid.Empty]))).Should().Throw<ArgumentException>();

    [Fact]
    public void Registrar_IdentificadoresRepetidos_Recusa() =>
        ((Action)(() => CriarGeracao([Id(1), Id(1)]))).Should().Throw<ArgumentException>();

    private static GeracaoDeEnvioAoInep CriarGeracao(IReadOnlyCollection<Guid> ids) => GeracaoDeEnvioAoInep.Registrar(
        new EdicaoDoEnemDaEtapa(Id(1), Id(2), "2026"), OrigemDoAtoDeTeste.Nova(), "codigo", "v1", new string('a', 64),
        new AutoriaDoRegistro("conta-ficticia", null, DateTimeOffset.UnixEpoch), ids);

    private static Guid[] CriarIds(int quantidade) => [.. Enumerable.Range(1, quantidade).Select(Id)];

    private static Guid Id(int valor) => Guid.Parse($"00000000-0000-0000-0000-{valor:x12}");
}
