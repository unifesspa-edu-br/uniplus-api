namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

public sealed class RespostasLidasDaInscricaoTests
{
    [Fact]
    public void AcrescentarDado_RespostasDaPessoa_SeparaInformadaDaCalculada()
    {
        OcorrenciaDeGrupoDaInscricaoRecord pessoa = new() { Id = Guid.NewGuid(), GrupoCodigo = "FAMILIA", MembroId = "pessoa-1" };
        RespostasLidasDaInscricao lidas = new([pessoa]);
        DefinicaoDaResposta definicao = new(TipoDoValorDeResposta.Texto, false, false);
        lidas.AcrescentarDado(pessoa.Id, OrigemDaResposta.Informada, "INFORMADA", JsonSerializer.SerializeToElement("valor"), definicao);
        lidas.AcrescentarDado(pessoa.Id, OrigemDaResposta.Calculada, "CALCULADA", JsonSerializer.SerializeToElement("resultado"), definicao);
        lidas.Grupos()["FAMILIA"].Single().Respostas.Keys.Should().Equal("INFORMADA");
        lidas.CalculadasDaOcorrencia(pessoa.Id)["CALCULADA"].GetString().Should().Be("resultado");
    }
}
