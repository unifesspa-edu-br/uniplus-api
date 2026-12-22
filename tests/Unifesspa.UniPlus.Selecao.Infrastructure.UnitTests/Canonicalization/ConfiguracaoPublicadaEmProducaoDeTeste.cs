namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

/// <summary>Lê a configuração dos processos já publicados em produção, a partir das cópias guardadas nas fixtures.</summary>
internal static class ConfiguracaoPublicadaEmProducaoDeTeste
{
    internal static ConfiguracaoPublicada Ler(string processo)
    {
        byte[] bytes = LerArquivo(processo, "envelope");
        string hash = JsonNode.Parse(bytes)!["hashesEdital"]!["hashSha256"]!.GetValue<string>();
        DocumentoCongelado documento = new(bytes, "0.0.59", PerfilCanonicoV1.Instancia.Algoritmo, hash);
        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(
            VersaoConfiguracao.Abrir(Guid.CreateVersion7(), documento, Guid.CreateVersion7(), "usuario-ficticio", DateTimeOffset.UnixEpoch));
        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
        return lido.Value!.Configuracao;
    }

    internal static byte[] LerArquivo(string processo, string tipo) => File.ReadAllBytes(Path.Join(
        AppContext.BaseDirectory, "Canonicalization", "Fixtures", "historicos-prd", $"{processo}-publicado-em-producao.{tipo}.json"));
}
