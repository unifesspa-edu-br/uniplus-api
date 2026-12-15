namespace Unifesspa.UniPlus.Configuracao.Application.Queries.Assinantes;

using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Kernel.Results;

public static class ObterAssinanteQueryHandler
{
    public static async Task<Result<AssinanteDto>> Handle(
        ObterAssinanteQuery query, IRepositorioDosAssinantes repositorio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repositorio);
        PessoaCadastradaParaAssinar? pessoa = await repositorio.ObterPorIdNaUnidadeAsync(query.Id, query.UnidadeId, cancellationToken).ConfigureAwait(false);
        return pessoa is null
            ? Result<AssinanteDto>.Failure(RecusasDoCadastroDeAssinantes.NaoEncontrado)
            : Result<AssinanteDto>.Success(pessoa.ToDto());
    }
}
