namespace Unifesspa.UniPlus.Selecao.Application.Services.InscricaoAdministrativa;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class LeituraDosRegistrosDaInscricao(
    IComprovanteDaInscricaoRepository comprovantes,
    IDocumentoDaInscricaoRepository documentos)
{
    public async Task<ConteudoDaInscricao> LerAsync(
        Inscricao inscricao, EnvelopeReidratado envelope, IReadOnlyList<EnvioDeFormulario> formulariosEnviados, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentNullException.ThrowIfNull(formulariosEnviados);
        IReadOnlyList<ArquivoAdministrativoDto> arquivos = await ArquivosAsync(inscricao.Id, envelope.Configuracao, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<EmissaoDoComprovante> emissoes = await comprovantes.ObterEmissoesAsync([inscricao.Id], cancellationToken).ConfigureAwait(false);
        DateTimeOffset? primeiroEnvio = emissoes.Count == 0 ? null : emissoes[0].Instante;
        return new ConteudoDaInscricao(inscricao, envelope, arquivos, primeiroEnvio, ComprovanteNaPosicao.NumeroDoUltimo(emissoes.Count))
        {
            FormulariosEnviados = formulariosEnviados,
        };
    }

    private async Task<IReadOnlyList<ArquivoAdministrativoDto>> ArquivosAsync(
        Guid inscricaoId, ConfiguracaoPublicada configuracao, CancellationToken cancellationToken)
    {
        IReadOnlyList<ApresentacaoDeDocumento> apresentacoes = await documentos.ListarApresentacoesDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ArquivoDaApresentacao> arquivos = await documentos.ListarArquivosDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        return ArquivosAdministrativos.Montar(apresentacoes, arquivos, configuracao);
    }

}
