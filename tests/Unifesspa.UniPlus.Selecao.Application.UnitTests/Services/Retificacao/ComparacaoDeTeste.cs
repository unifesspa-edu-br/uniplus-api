namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json.Nodes;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

/// <summary>Compara um arquivo com o documento que a versão publicada projeta, com o esquema real.</summary>
internal static class ComparacaoDeTeste
{
    private static readonly VersaoConfiguracao Versao = VersaoConfiguracao.Abrir(
        Guid.NewGuid(), new DocumentoCongelado([1], "0.0.57", "canonical-json/sha256@v1", new string('a', 64)),
        Guid.NewGuid(), "sub", DateTimeOffset.UnixEpoch);

    internal static AlteracoesDoDocumento Comparar(string gravada, string arquivo)
    {
        IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
        projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(_ => Result<JsonObject>.Success(JsonNode.Parse(gravada)!.AsObject()));
        ComparacaoComAVersaoBase comparacao = new(projecao, new EsquemaDoDocumentoDaConfiguracao());
        return comparacao.Comparar(Versao, JsonNode.Parse(arquivo)!.AsObject());
    }
}
