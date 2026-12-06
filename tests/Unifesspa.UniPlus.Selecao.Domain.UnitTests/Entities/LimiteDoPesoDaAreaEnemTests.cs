namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class LimiteDoPesoDaAreaEnemTests
{
    [Theory]
    [InlineData("99.99", "1000")]
    [InlineData("12.5000", "999.999")]
    public void Criar_ValoresValidos_Aceita(string peso, string corte)
    {
        Criar(peso, corte).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData("100", "1", "areas[0].peso")]
    [InlineData("1.234", "1", "areas[0].peso")]
    [InlineData("1", "1.2345", "areas[0].corte")]
    public void Criar_ValorForaDaPrecisao_RecusaSemRepetirValor(string peso, string corte, string campo)
    {
        ArgumentNullException.ThrowIfNull(campo);
        FieldError erro = Criar(peso, corte).Errors.Should().ContainSingle().Subject;
        erro.Field.Should().Be(campo);
        erro.Error.Code.Should().Be(CodigosDeValidacao.Formato);
        erro.Error.Message.Should().NotContain(campo.EndsWith("peso", StringComparison.Ordinal) ? peso : corte);
    }

    [Fact]
    public void Criar_CorteAcimaDaFaixa_Recusa()
    {
        Criar("1", "1000.001").Errors.Should().ContainSingle(e => e.Field == "areas[0].corte");
    }

    [Fact]
    public void Criar_PesoECorteInvalidos_AcumulaRecusas()
    {
        Criar("1.234", "1.2345").Errors.Select(e => e.Field).Should().Equal("areas[0].peso", "areas[0].corte");
    }

    private static Result<GrupoPesoAreaEnemCongelado> Criar(string peso, string corte) =>
        GrupoPesoAreaEnemCongelado.Criar("GRUPO", "Grupo", "Base", [("AREA", "Área",
            decimal.Parse(peso, System.Globalization.CultureInfo.InvariantCulture),
            decimal.Parse(corte, System.Globalization.CultureInfo.InvariantCulture))]);
}
