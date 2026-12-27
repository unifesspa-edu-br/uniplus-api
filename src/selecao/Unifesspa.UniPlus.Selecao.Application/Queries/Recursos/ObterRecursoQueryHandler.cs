namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

/// <summary>A última versão do recurso apresentado pelo dono do token no prazo, com os documentos enviados até agora.</summary>
public static class ObterRecursoQueryHandler
{
    public static async Task<Result<RecursoDto>> Handle(
        ObterRecursoQuery query,
        ConsultaDoRecursoApresentado consulta,
        IDocumentosDoRecurso documentos,
        DecisoesPublicadasDoRecurso decisoes,
        TimeProvider relogio,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        ArgumentNullException.ThrowIfNull(documentos);
        ArgumentNullException.ThrowIfNull(decisoes);
        ArgumentNullException.ThrowIfNull(relogio);
        Result<RecursoLido> lido = await consulta.ObterAsync(query.ProcessoSeletivoId, query.PrazoId, cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure)
        {
            return Result<RecursoDto>.Failure(lido.Error!);
        }

        RecursoDto resposta = await MontarRespostaAsync(lido.Value!, documentos, decisoes, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return Result<RecursoDto>.Success(resposta);
    }

    private static async Task<RecursoDto> MontarRespostaAsync(RecursoLido lido, IDocumentosDoRecurso documentos,
        DecisoesPublicadasDoRecurso decisoes, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        ArquivosDoRecurso arquivos = await documentos
            .ListarArquivosDoPrazoAsync(lido.Inscricao.Id, lido.Recurso.PrazoDeRecursoId, cancellationToken).ConfigureAwait(false);

        RecursoDto recurso = ProjecaoDoRecurso.Atual(lido, arquivos, agora);
        return recurso with
        {
            DecisoesPublicadas = await decisoes.ListarAsync(lido.Recurso, cancellationToken).ConfigureAwait(false),
        };
    }
}
