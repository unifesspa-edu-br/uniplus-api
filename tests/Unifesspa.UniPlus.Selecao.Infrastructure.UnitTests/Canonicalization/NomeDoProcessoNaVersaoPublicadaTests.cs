namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class NomeDoProcessoNaVersaoPublicadaTests
{
    private const string Psr = "psr-publicado-em-producao.envelope.json";
    private const string ResumoDoPsr = "bae1a87df1d486d9fe3a5235ce1975e76fcfd908bb6fd18a9d2628b5b2da12d3";
    private const string Medicina = "medicina-publicado-em-producao.envelope.json";
    private const string ResumoDaMedicina = "f2e9014e3517d6a37f7ff05f7032b0cd62541b576c8839c09fbc485f73dca4ae";

    [Theory(DisplayName = "A versão já gravada devolve o nome do processo, sem regra de abreviação do nome, e o conteúdo e o resumo não mudam")]
    [InlineData(Psr, ResumoDoPsr, "Processo Seletivo Regular - PSR/2027")]
    [InlineData(Medicina, ResumoDaMedicina, "Processo Seletivo Regular para o curso de Medicina da Unifesspa 2027")]
    public void Reidratar_VersaoGravada_DevolveONomeSemMudarOResumo(string arquivo, string resumo, string nome)
    {
        byte[] gravados = Bytes(arquivo);
        VersaoConfiguracao versao = Versao(gravados);

        Result<EnvelopeReidratado> lida = new EnvelopeCodec().Reidratar(versao);

        lida.IsSuccess.Should().BeTrue();
        lida.Value!.Configuracao.Nome.Should().Be(nome);
        lida.Value.Configuracao.RegraDoNomeAbreviado.Should().BeNull();
        versao.HashConfiguracao.Should().Be(resumo);
        PerfilCanonicoV1.Instancia.HashHex(gravados).Should().Be(resumo);
    }

    [Fact(DisplayName = "A versão gravada sem o nome do processo continua recusada")]
    public void Reidratar_VersaoSemNome_Recusa()
    {
        JsonObject semNome = JsonNode.Parse(Bytes(Psr))!.AsObject();
        semNome.Remove("nome");

        Result<EnvelopeReidratado> lida = new EnvelopeCodec().Reidratar(Versao(PerfilCanonicoV1.Instancia.Serializar(semNome)));

        lida.IsFailure.Should().BeTrue();
        lida.Error!.Message.Should().Contain("nome");
    }

    private static byte[] Bytes(string arquivo) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Canonicalization", "Fixtures", "historicos-prd", arquivo));

    private static VersaoConfiguracao Versao(byte[] bytes)
    {
        string resumoDoEdital = JsonNode.Parse(bytes)!["hashesEdital"]!["hashSha256"]!.GetValue<string>();
        DocumentoCongelado documento = new(bytes, "0.0.59", PerfilCanonicoV1.Instancia.Algoritmo, resumoDoEdital);
        return VersaoConfiguracao.Abrir(Guid.CreateVersion7(), documento, Guid.CreateVersion7(), "usuario-ficticio", DateTimeOffset.UnixEpoch);
    }
}
