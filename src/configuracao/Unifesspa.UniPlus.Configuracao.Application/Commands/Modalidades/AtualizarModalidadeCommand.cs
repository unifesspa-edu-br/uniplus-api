namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Modalidades;

using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Substitui nome, descrição e base legal. Omitir descrição ou base legal apaga o valor; campos adicionais são recusados.</summary>
public sealed record AtualizarModalidadeCommand(
    Guid Id,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? Nome,
    [property: Description("Opcional; omitir apaga o valor gravado.")]
    string? Descricao = null,
    [property: Description("Opcional; omitir apaga o valor gravado.")]
    string? BaseLegal = null) : ICommand<Result>
{
    [JsonExtensionData]
    public IDictionary<string, JsonElement>? OutrosCampos { get; init; }
}
