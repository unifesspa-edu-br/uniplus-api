namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class GeracaoDeEnvioAoInepTests
{
    private static readonly Guid ProcessoId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid EtapaId = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly DateTimeOffset Instante = DateTimeOffset.Parse("2026-01-01T00:00:00Z", System.Globalization.CultureInfo.InvariantCulture);
    private static readonly string Hash = new('a', 64);
    private static EdicaoDoEnemDaEtapa Edicao => new(ProcessoId, EtapaId, "2026");
    private static AutoriaDoRegistro Autoria => new("conta-ficticia", " Nome fictício ", Instante);
    private static OrigemDoAtoDaBanca Origem { get; } = new(
        Guid.Parse("00000000-0000-0000-0000-000000000003"), Guid.Parse("00000000-0000-0000-0000-000000000004"), Guid.Parse("00000000-0000-0000-0000-000000000005"));

    [Fact]
    public void Registrar_DadosValidos_ConservaOsDados()
    {
        GeracaoDeEnvioAoInep geracao = GeracaoDeEnvioAoInep.Registrar(Edicao, Origem, "codigo", "v1", Hash, Autoria, [Guid.NewGuid(), Guid.NewGuid()]);
        geracao.Id.Should().NotBeEmpty();
        geracao.ProcessoSeletivoId.Should().Be(ProcessoId);
        geracao.EtapaProcessoId.Should().Be(EtapaId);
        geracao.EdicaoCodigo.Should().Be("2026");
        geracao.LeiauteCodigo.Should().Be("codigo");
        geracao.LeiauteVersao.Should().Be("v1");
        geracao.LeiauteHash.Should().Be(Hash);
        geracao.GeradoPor.Should().Be("conta-ficticia");
        geracao.GeradoPorNome.Should().Be("Nome fictício");
        geracao.GeradoEm.Should().Be(Instante);
        geracao.TotalDeCpfs.Should().Be(2);
    }

    [Fact(DisplayName = "guarda a fase, a versão da configuração e a banca em que o envio foi autorizado")]
    public void Registrar_ComOrigem_GuardaAOrigem()
    {
        GeracaoDeEnvioAoInep geracao = GeracaoDeEnvioAoInep.Registrar(Edicao, Origem, "codigo", "v1", Hash, Autoria, [Guid.NewGuid()]);

        geracao.Origem.Should().Be(Origem);
        geracao.Origem!.TipoFaseOrigemId.Should().Be(Guid.Parse("00000000-0000-0000-0000-000000000003"));
        geracao.Origem.VersaoConfiguracaoId.Should().Be(Guid.Parse("00000000-0000-0000-0000-000000000004"));
        geracao.Origem.BancaId.Should().Be(Guid.Parse("00000000-0000-0000-0000-000000000005"));
    }

    [Fact(DisplayName = "o envio sem origem é recusado")]
    public void Registrar_OrigemNula_Recusa() =>
        ((Action)(() => GeracaoDeEnvioAoInep.Registrar(Edicao, null!, "codigo", "v1", Hash, Autoria, [Guid.NewGuid()]))).Should().Throw<ArgumentNullException>();

    [Fact]
    public void Registrar_EdicaoNula_Recusa() =>
        ((Action)(() => GeracaoDeEnvioAoInep.Registrar(null!, Origem, "codigo", "v1", Hash, Autoria, [Guid.NewGuid()]))).Should().Throw<ArgumentNullException>();

    [Fact]
    public void Registrar_AutoriaNula_Recusa() =>
        ((Action)(() => GeracaoDeEnvioAoInep.Registrar(Edicao, Origem, "codigo", "v1", Hash, null!, [Guid.NewGuid()]))).Should().Throw<ArgumentNullException>();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Registrar_CodigoDoLeiauteEmBranco_Recusa(string? codigo) =>
        ((Action)(() => GeracaoDeEnvioAoInep.Registrar(Edicao, Origem, codigo!, "v1", Hash, Autoria, [Guid.NewGuid()]))).Should().Throw<ArgumentException>();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Registrar_VersaoDoLeiauteEmBranco_Recusa(string? versao) =>
        ((Action)(() => GeracaoDeEnvioAoInep.Registrar(Edicao, Origem, "codigo", versao!, Hash, Autoria, [Guid.NewGuid()]))).Should().Throw<ArgumentException>();

    [Theory]
    [InlineData(63, 'a')]
    [InlineData(65, 'a')]
    [InlineData(64, 'A')]
    [InlineData(64, 'g')]
    public void Registrar_HashDoLeiauteInvalido_Recusa(int tamanho, char caractere) =>
        ((Action)(() => GeracaoDeEnvioAoInep.Registrar(Edicao, Origem, "codigo", "v1", new string(caractere, tamanho), Autoria, [Guid.NewGuid()])))
            .Should().Throw<ArgumentException>().WithMessage("O hash do leiaute deve ser um SHA-256 em hexadecimal minúsculo.*");
}
