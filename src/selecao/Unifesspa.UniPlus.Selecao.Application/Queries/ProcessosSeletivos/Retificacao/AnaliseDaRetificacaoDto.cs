namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;

using Domain.ProcessosSeletivos.Retificacao;

using DTOs;

using Kernel.Results;

public sealed record AnaliseDaRetificacaoDto(IReadOnlyList<ParteAlterada> PartesAlteradas, IReadOnlyList<FieldError> Errors)
{
    public IReadOnlyList<ItemConformidadeDto> DeclaracoesMantidasAusentes { get; init; } = [];
}
