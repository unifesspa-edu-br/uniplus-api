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

    /// <summary>Avisos que não impedem o envio; hoje, a fase que ficou sem assinantes.</summary>
    public IReadOnlyList<AvisoConformidadeDto> Avisos { get; init; } = [];

    /// <summary>Quem assinava cada fase e quem assina no arquivo, para exibição; vazio quando não há assinantes a mostrar.</summary>
    public IReadOnlyList<AssinantesDaFaseNaRetificacaoDto> AssinantesDasFases { get; init; } = [];
}
