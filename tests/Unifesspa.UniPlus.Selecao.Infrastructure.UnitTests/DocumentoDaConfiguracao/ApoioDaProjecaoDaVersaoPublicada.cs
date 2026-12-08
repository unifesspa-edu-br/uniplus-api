namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

internal static class ApoioDaProjecaoDaVersaoPublicada
{
    internal const string MensagemDaRecusa = "A versão publicada não pôde ser lida. Nada foi gravado; avise a equipe de suporte.";

    internal static ProjecaoDaVersaoPublicada CriarProjecao() => CriarProjecao(new EsquemaDoDocumentoDaConfiguracao());

    internal static ProjecaoDaVersaoPublicada CriarProjecao(EsquemaDoDocumentoDaConfiguracao esquema) =>
        new(esquema, NullLogger<ProjecaoDaVersaoPublicada>.Instance);

    internal static void ConferirRecusa(Result<JsonObject> resultado)
    {
        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(ErrosCodecEnvelope.EnvelopeMalformado);
        resultado.Error.Message.Should().Be(MensagemDaRecusa);
        resultado.Errors.Should().ContainSingle().Which.Field.Should().BeNull();
    }
}
