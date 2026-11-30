namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.NotasDoEnem;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;

public sealed class LeiauteDoInepDtoTests
{
    [Fact]
    public void De_LeiautesDeEnvioERetorno_ExibeCoberturaApenasNoRetorno()
    {
        LeiauteDoInepDto envio = LeiauteDoInepDto.De(CatalogoDeLeiautesDoInep.EnemEnvioV1);
        LeiauteDoInepDto retorno = LeiauteDoInepDto.De(CatalogoDeLeiautesDoInep.EnemRetornoV1);

        envio.PrimeiraEdicaoAtendida.Should().BeNull();
        envio.UltimaEdicaoAtendida.Should().BeNull();
        retorno.PrimeiraEdicaoAtendida.Should().Be(2024);
        retorno.UltimaEdicaoAtendida.Should().BeNull();
    }
}
