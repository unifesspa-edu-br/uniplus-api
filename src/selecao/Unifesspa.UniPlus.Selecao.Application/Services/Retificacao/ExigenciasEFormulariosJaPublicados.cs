namespace Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Consulta a última versão publicada de cada exigência e formulário.</summary>
public sealed class ExigenciasEFormulariosJaPublicados(IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs)
{
    public async Task<Result<PartesJaPublicadasLidas>> LerAsync(Guid processoId, CancellationToken cancellationToken)
    {
        IReadOnlyList<VersaoConfiguracao> versoes = await processos.ObterVersoesAsync(processoId, cancellationToken).ConfigureAwait(false);
        return Ler(versoes);
    }

    private Result<PartesJaPublicadasLidas> Ler(IReadOnlyList<VersaoConfiguracao> versoes)
    {
        Dictionary<string, ExigenciaJaPublicada> exigencias = new(StringComparer.Ordinal);
        Dictionary<string, VersaoConfiguracao> formularios = new(StringComparer.Ordinal);
        foreach (VersaoConfiguracao versao in versoes.OrderBy(static versao => versao.NumeroVersao))
        {
            Result<EnvelopeReidratado> envelope = codecs.Reidratar(versao);
            if (envelope.IsFailure) return Result<PartesJaPublicadasLidas>.Failure(envelope.Error!);
            foreach (DocumentoExigido exigencia in envelope.Value!.Configuracao.Exigencias.DocumentosExigidos)
                exigencias[exigencia.Chave.Valor] = new(exigencia.Id, versao);
            foreach (FormularioProcesso formulario in envelope.Value.Configuracao.Coleta.Formularios)
                formularios[formulario.Codigo.Valor] = versao;
        }
        return Result<PartesJaPublicadasLidas>.Success(new(exigencias, formularios));
    }
}
