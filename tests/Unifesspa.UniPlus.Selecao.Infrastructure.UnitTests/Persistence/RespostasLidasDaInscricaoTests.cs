namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

public sealed class RespostasLidasDaInscricaoTests
{
    [Fact]
    public void Grupos_MaioridadeCalculada_ReidrataReferenciaSemIncluirNaDeclaracao()
    {
        OcorrenciaDeGrupoDaInscricaoRecord pessoa = new() { Id = Guid.NewGuid(), GrupoCodigo = "FAMILIA", MembroId = "irma" };
        RespostasLidasDaInscricao lidas = new([pessoa]);
        DateOnly referencia = new(2027, 1, 29);
        lidas.AcrescentarDado(pessoa.Id, OrigemDaResposta.Calculada, IdadeDoMembro.Maioridade,
            JsonSerializer.SerializeToElement(false), new(TipoDoValorDeResposta.SimOuNao, false, false), referencia);
        RespostaCalculadaComData maioridade = lidas.Grupos()["FAMILIA"].Single().Calculadas[IdadeDoMembro.Maioridade];
        maioridade.Resposta.GetBoolean().Should().BeFalse();
        maioridade.Referencia.Should().Be(referencia);
        lidas.Grupos()["FAMILIA"].Single().Respostas.Should().BeEmpty();
    }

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
