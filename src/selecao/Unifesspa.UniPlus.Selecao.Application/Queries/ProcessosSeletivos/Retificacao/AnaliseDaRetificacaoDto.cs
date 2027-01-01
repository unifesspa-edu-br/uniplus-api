namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;

using Domain.ProcessosSeletivos.Retificacao;

using DTOs;

using Kernel.Results;

public sealed record AnaliseDaRetificacaoDto(IReadOnlyList<ParteAlterada> PartesAlteradas, IReadOnlyList<FieldError> Errors)
{
    public IReadOnlyList<ItemConformidadeDto> DeclaracoesMantidasAusentes { get; init; } = [];

    /// <summary>Avisos que não impedem o envio; hoje, a fase que ficou sem assinantes.</summary>
    public IReadOnlyList<AvisoConformidadeDto> Avisos { get; init; } = [];

    /// <summary>Quem assinava cada fase e quem assina no arquivo, para exibição; vazio quando não há assinantes a mostrar.</summary>
    public IReadOnlyList<AssinantesDaFaseNaRetificacaoDto> AssinantesDasFases { get; init; } = [];
}
