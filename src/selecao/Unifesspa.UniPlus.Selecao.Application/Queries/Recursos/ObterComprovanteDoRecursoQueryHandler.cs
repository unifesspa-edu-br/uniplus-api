namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>O comprovante de uma versão enviada do recurso.</summary>
public static class ObterComprovanteDoRecursoQueryHandler
{
    public static async Task<Result<ComprovanteDoRecursoDto>> Handle(
        ObterComprovanteDoRecursoQuery query,
        ConsultaDoRecursoApresentado consulta,
        MontagemDoComprovanteDoRecurso montagem,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        ArgumentNullException.ThrowIfNull(montagem);
        Result<RecursoLido> lido = await consulta.ObterAsync(query.ProcessoSeletivoId, query.PrazoId, cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure)
        {
            return Result<ComprovanteDoRecursoDto>.Failure(lido.Error!);
        }

        VersaoDoRecurso? versao = lido.Value!.Recurso.Versoes.SingleOrDefault(v => v.Numero == query.Numero);

        return versao is null
            ? Result<ComprovanteDoRecursoDto>.Failure(new DomainError(RecursoErrorCodes.VersaoNaoEncontrada, "Este recurso não tem a versão informada."))
            : Result<ComprovanteDoRecursoDto>.Success(await montagem.MontarAsync(lido.Value!, versao, cancellationToken).ConfigureAwait(false));
    }
}
