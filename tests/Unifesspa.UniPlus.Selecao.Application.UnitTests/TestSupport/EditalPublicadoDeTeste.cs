namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

/// <summary>A configuração dos editais publicados guardados como referência, <c>psr</c> e <c>medicina</c>.</summary>
internal static class EditalPublicadoDeTeste
{
    internal static ConfiguracaoPublicada Configuracao(string processo)
    {
        byte[] bytes = Bytes(processo, "envelope");
        string hash = JsonNode.Parse(bytes)!["hashesEdital"]!["hashSha256"]!.GetValue<string>();
        DocumentoCongelado documento = new(bytes, "0.0.59", PerfilCanonicoV1.Instancia.Algoritmo, hash);
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(
            Guid.CreateVersion7(), documento, Guid.CreateVersion7(), "usuario-ficticio", DateTimeOffset.UnixEpoch);
        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(versao);
        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);

        return lido.Value!.Configuracao;
    }

    internal static byte[] Bytes(string processo, string tipo) =>
        File.ReadAllBytes(Path.Join(AppContext.BaseDirectory, "historicos-prd", $"{processo}-publicado-em-producao.{tipo}.json"));
}
