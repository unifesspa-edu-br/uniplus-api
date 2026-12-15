namespace Unifesspa.UniPlus.Configuracao.Application.Queries.Assinantes;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Kernel.Results;

public static class ListarAssinantesDaUnidadeQueryHandler
{
    public static async Task<Result<IReadOnlyList<AssinanteDto>>> Handle(
        ListarAssinantesDaUnidadeQuery query, IRepositorioDosAssinantes repositorio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repositorio);
        IReadOnlyList<PessoaCadastradaParaAssinar> pessoas = await repositorio.ListarDaUnidadeAsync(query.UnidadeId, cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<AssinanteDto>>.Success([.. pessoas.Select(AssinanteMapping.ToDto)]);
    }
}
