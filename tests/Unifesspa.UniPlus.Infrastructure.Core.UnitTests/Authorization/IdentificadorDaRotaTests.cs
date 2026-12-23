namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authorization;

using AwesomeAssertions;

using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Infrastructure.Core.Authorization;

public sealed class IdentificadorDaRotaTests
{
    private const string Parametro = "processoSeletivoId";

    private static readonly Guid Identificador = Guid.Parse("0198f3a0-0000-7000-8000-000000000001");

    [Fact]
    public void Ler_ParametroComTextoDeGuid_DevolveOIdentificador() =>
        IdentificadorDaRota.Ler(RotaCom(Identificador.ToString()), Parametro).Should().Be(Identificador);

    [Fact]
    public void Ler_ParametroJaConvertidoEmGuid_DevolveOIdentificador() =>
        IdentificadorDaRota.Ler(RotaCom(Identificador), Parametro).Should().Be(Identificador);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nao-e-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void Ler_ValorQueNaoIdentificaRegistro_DevolveGuidVazio(string? valor) =>
        IdentificadorDaRota.Ler(RotaCom(valor), Parametro).Should().Be(Guid.Empty);

    [Fact]
    public void Ler_ParametroAusenteDaRota_DevolveGuidVazio() =>
        IdentificadorDaRota.Ler(RotaCom(Identificador), "faseId").Should().Be(Guid.Empty);

    [Fact]
    public void Ler_RotaNula_LancaExcecaoDeArgumento()
    {
        Action leitura = () => IdentificadorDaRota.Ler(null!, Parametro);

        leitura.Should().Throw<ArgumentNullException>().WithParameterName("rota");
    }

    private static RouteData RotaCom(object? valor) => new(new RouteValueDictionary { [Parametro] = valor });
}
