namespace Unifesspa.UniPlus.Selecao.Infrastructure.Observabilidade;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using Persistence;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

/// <summary>Lê no banco os arquivos que esperam verificação e entrega o retrato às medidas.</summary>
public sealed class AmostragemDosArquivosEmVerificacao(UniPlusDbContext contexto, MetricasDaVerificacaoDeArquivos metricas)
{
    public async Task ExecutarAsync(CancellationToken cancellationToken)
    {
        // Uma consulta de agregação, sem trava, sobre o índice dos arquivos em verificação. A idade conta da
        // confirmação do envio, que um novo pedido de verificação não muda.
        var retrato = await contexto.ArquivosDaApresentacao
            .Where(static a => a.Situacao == SituacaoDoArquivoDoCandidato.EmVerificacao)
            .GroupBy(static _ => 1)
            .Select(static grupo => new { Quantidade = grupo.LongCount(), MaisAntiga = grupo.Min(a => a.ConfirmadoEm) })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        metricas.AtualizarAmostra(retrato?.Quantidade ?? 0, retrato?.MaisAntiga);
    }
}
