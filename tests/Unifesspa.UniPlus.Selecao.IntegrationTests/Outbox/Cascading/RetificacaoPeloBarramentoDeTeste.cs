namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Wolverine;

/// <summary>A retificação pelo comando real, com o documento da versão vigente sem mudança e o <c>If-Match</c> dela.</summary>
internal static class RetificacaoPeloBarramentoDeTeste
{
    /// <summary>
    /// Monta o comando com o documento e o ETag da versão vigente lidos pela consulta de exportação; <paramref name="alterarODocumento"/>
    /// muda o documento antes do envio, para o teste retificar o que quer provar.
    /// </summary>
    internal static async Task<RetificarProcessoSeletivoCommand> ComandoAsync(
        IServiceProvider servicos, Guid processoId, string motivo, string numero, Guid documentoEditalId, DadosDoAto ato,
        Action<JsonObject>? alterarODocumento = null)
    {
        VersaoPublicadaExportadaDto vigente = await VigenteAsync(servicos, processoId);
        alterarODocumento?.Invoke(vigente.Documento);

        return new RetificarProcessoSeletivoCommand(
            processoId,
            PrecondicaoIfMatch.DeTags([vigente.ETag]),
            vigente.Documento.ToJsonString(),
            motivo,
            new EditalDeclarado(numero, null, null, documentoEditalId, null),
            ato);
    }

    private static async Task<VersaoPublicadaExportadaDto> VigenteAsync(IServiceProvider servicos, Guid processoId)
    {
        ArgumentNullException.ThrowIfNull(servicos);
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        Result<VersaoPublicadaExportadaDto> vigente = await escopo.ServiceProvider.GetRequiredService<IMessageBus>()
            .InvokeAsync<Result<VersaoPublicadaExportadaDto>>(new ExportarVersaoPublicadaQuery(processoId, null));
        vigente.IsSuccess.Should().BeTrue(vigente.Error?.Message);

        return vigente.Value!;
    }

    internal static async Task<Result> InvocarAsync(IMessageBus bus, RetificarProcessoSeletivoCommand comando)
    {
        ArgumentNullException.ThrowIfNull(bus);
        Result<string> resultado = await bus.InvokeAsync<Result<string>>(comando);

        return Resumir(resultado);
    }

    internal static Result Resumir(Result<string> resultado)
    {
        ArgumentNullException.ThrowIfNull(resultado);

        return resultado.IsSuccess ? Result.Success() : Result.ValidationFailure(resultado.Errors);
    }
}
