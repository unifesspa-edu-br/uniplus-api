namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Um recurso que o julgamento reúne, com o resultado contestado, que rege o formulário, e os arquivos dele.</summary>
internal sealed record RecursoReunido(RecursoApresentado Recurso, ResultadoRecorrivel Resultado, ArquivosDoRecurso Arquivos)
{
    internal VersaoDoRecurso Versao => Recurso.VersaoAtual;
}

/// <summary>
/// Lê os recursos que um julgamento reúne, só na última versão apresentada no prazo. O conteúdo volta decifrado: chame depois de
/// o acesso ao julgamento ter sido registrado.
/// </summary>
public sealed class RecursosReunidosNoJulgamento(
    IRecursosApresentados recursos, LeituraDosResultadosRecorriveis resultados, IDocumentosDoRecurso documentos)
{
    internal async Task<Result<IReadOnlyList<RecursoReunido>>> ListarAsync(JulgamentoDeRecurso julgamento, CancellationToken cancellationToken)
    {
        Guid[] decisoes = [.. julgamento.Recursos.Select(static recurso => recurso.DecisaoRecorridaId)];
        IReadOnlyList<RecursoApresentado> apresentados = await recursos
            .ListarDasDecisoesAsync(julgamento.InscricaoId, decisoes, cancellationToken).ConfigureAwait(false);
        List<RecursoReunido> reunidos = [];
        foreach (RecursoApresentado apresentado in apresentados)
        {
            Result<RecursoReunido> reunido = await ReunirAsync(julgamento, apresentado, cancellationToken).ConfigureAwait(false);
            if (reunido.IsFailure) { return Result<IReadOnlyList<RecursoReunido>>.Failure(reunido.Error!); }

            reunidos.Add(reunido.Value!);
        }

        return Result<IReadOnlyList<RecursoReunido>>.Success(reunidos);
    }

    private async Task<Result<RecursoReunido>> ReunirAsync(
        JulgamentoDeRecurso julgamento, RecursoApresentado apresentado, CancellationToken cancellationToken)
    {
        Result<ResultadoRecorrivel> resultado = await resultados
            .ObterAsync(julgamento.ProcessoSeletivoId, apresentado.PrazoDeRecursoId, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure) { return Result<RecursoReunido>.Failure(resultado.Error!); }

        ArquivosDoRecurso arquivos = await documentos
            .ListarArquivosDoPrazoAsync(julgamento.InscricaoId, apresentado.PrazoDeRecursoId, cancellationToken).ConfigureAwait(false);

        return Result<RecursoReunido>.Success(new(apresentado, resultado.Value!, arquivos));
    }
}
