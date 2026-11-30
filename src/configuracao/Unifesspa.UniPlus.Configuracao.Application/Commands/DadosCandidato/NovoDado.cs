namespace Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TiposProcesso;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A gravação de um dado recém-cadastrado, declarado ou derivado: o código é único entre todos os
/// dados, desativados inclusive, e nunca é reutilizado.
/// </summary>
internal static class NovoDado
{
    private const string IndiceUnicoDoCodigo = RestricoesDoBanco.DadoDoCandidatoCodigoUnico;

    public static async Task<Result<Guid>> GravarAsync(
        DadoCandidato dado,
        IDadoCandidatoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        if (await repository.CodigoExisteAsync(dado.Codigo, cancellationToken).ConfigureAwait(false))
        {
            return Result<Guid>.Failure(CodigoJaExiste());
        }

        await repository.AdicionarAsync(dado, cancellationToken).ConfigureAwait(false);
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (UniqueConstraintViolation.EhConflito(exception, IndiceUnicoDoCodigo))
        {
            // Sem descartar, a inserção continua rastreada e o SaveChangesAsync do outbox a repete
            // fora deste catch, e o 409 vira 500.
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result<Guid>.Failure(CodigoJaExiste());
        }

        return Result<Guid>.Success(dado.Id);
    }

    private static DomainError CodigoJaExiste() => new(
        DadoCandidatoErrorCodes.CodigoJaExiste,
        "Já existe um dado com o código informado; o código de um dado nunca é reutilizado.");
}
