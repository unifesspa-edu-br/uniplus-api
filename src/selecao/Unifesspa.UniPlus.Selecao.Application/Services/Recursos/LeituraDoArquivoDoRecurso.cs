namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Um arquivo do recurso da pessoa, com o que há para ela no prazo e os demais arquivos do mesmo recurso.</summary>
public sealed record ArquivoLidoDoRecurso(SituacaoNoPrazo Situacao, ArquivosDoRecurso DoRecurso, ArquivoDaApresentacao Arquivo);

/// <summary>
/// Acha o arquivo entre os do recurso da própria pessoa no prazo. O de outra pessoa, o de outro prazo e o da inscrição respondem como
/// inexistentes.
/// </summary>
public sealed class LeituraDoArquivoDoRecurso(ConsultaDoRecursoApresentado consulta, IDocumentosDoRecurso documentos)
{
    public async Task<Result<ArquivoLidoDoRecurso>> ParaAbrirAsync(Guid processoSeletivoId, Guid prazoId, Guid arquivoId, CancellationToken cancellationToken)
    {
        Result<SituacaoNoPrazo> situacao = await consulta
            .SituacaoAsync(processoSeletivoId, prazoId, "abrir o documento do recurso", cancellationToken).ConfigureAwait(false);

        return await AcharAsync(situacao, arquivoId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>O mesmo que <see cref="ParaAbrirAsync"/>, com a inscrição travada até o fim da transação.</summary>
    public async Task<Result<ArquivoLidoDoRecurso>> ParaAlterarAsync(
        Guid processoSeletivoId, Guid prazoId, Guid arquivoId, string acao, CancellationToken cancellationToken)
    {
        Result<SituacaoNoPrazo> situacao = await consulta
            .SituacaoTravadaAsync(processoSeletivoId, prazoId, acao, cancellationToken).ConfigureAwait(false);

        return await AcharAsync(situacao, arquivoId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ArquivoLidoDoRecurso>> AcharAsync(Result<SituacaoNoPrazo> situacao, Guid arquivoId, CancellationToken cancellationToken)
    {
        if (situacao.IsFailure)
        {
            return Result<ArquivoLidoDoRecurso>.Failure(situacao.Error!);
        }

        ArquivosDoRecurso doRecurso = await documentos
            .ListarArquivosDoPrazoAsync(situacao.Value!.Inscricao.Id, situacao.Value.Resultado.Prazo.Id, cancellationToken).ConfigureAwait(false);

        return doRecurso.Obter(arquivoId) is { } arquivo
            ? Result<ArquivoLidoDoRecurso>.Success(new(situacao.Value, doRecurso, arquivo))
            : Result<ArquivoLidoDoRecurso>.Failure(AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado);
    }
}
