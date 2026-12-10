namespace Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Consulta a última versão publicada em que cada exigência apareceu.</summary>
public sealed class ExigenciasJaPublicadas(
    IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs)
{
    public async Task<Result<IReadOnlyDictionary<string, ExigenciaJaPublicada>>> LerAsync(Guid processoId, CancellationToken cancellationToken)
    {
        IReadOnlyList<VersaoConfiguracao> versoes = await processos.ObterVersoesAsync(processoId, cancellationToken).ConfigureAwait(false);
        Dictionary<string, ExigenciaJaPublicada> identidades = new(StringComparer.Ordinal);
        foreach (VersaoConfiguracao versao in versoes.OrderBy(static versao => versao.NumeroVersao))
        {
            Result<EnvelopeReidratado> envelope = codecs.Reidratar(versao);
            if (envelope.IsFailure) return Result<IReadOnlyDictionary<string, ExigenciaJaPublicada>>.Failure(envelope.Error!);
            foreach (DocumentoExigido exigencia in envelope.Value!.Configuracao.Exigencias.DocumentosExigidos)
            {
                identidades[exigencia.Chave.Valor] = new(exigencia.Id, versao);
            }
        }
        return Result<IReadOnlyDictionary<string, ExigenciaJaPublicada>>.Success(identidades);
    }
}
