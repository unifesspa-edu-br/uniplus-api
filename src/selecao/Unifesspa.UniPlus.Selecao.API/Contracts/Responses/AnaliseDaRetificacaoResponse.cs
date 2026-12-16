namespace Unifesspa.UniPlus.Selecao.API.Contracts.Responses;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <summary>Partes alteradas e causas encontradas na análise.</summary>
public sealed record AnaliseDaRetificacaoResponse(
    IReadOnlyList<ParteAlterada> PartesAlteradas,
    IReadOnlyList<ItemDeErroDeCampo> Errors)
{
    public IReadOnlyList<ItemConformidadeDto> DeclaracoesMantidasAusentes { get; init; } = [];
}
