namespace Unifesspa.UniPlus.Selecao.Application.Services.InscricaoAdministrativa;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class LeituraDosRegistrosDaInscricao(
    IComprovanteDaInscricaoRepository comprovantes,
    IDocumentoDaInscricaoRepository documentos,
    IEnviosDeFormulario envios)
{
    public async Task<ConteudoDaInscricao> LerAsync(
        Inscricao inscricao, EnvelopeReidratado envelope, ProjecaoDaInscricao projecao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentNullException.ThrowIfNull(projecao);
        IReadOnlyList<ArquivoAdministrativoDto> arquivos = await ArquivosAsync(inscricao.Id, envelope.Configuracao, cancellationToken).ConfigureAwait(false);
        DateTimeOffset? primeiroEnvio = await PrimeiroEnvioAsync(inscricao.Id, projecao, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<EmissaoDoComprovante> emissoes = await comprovantes.ObterEmissoesAsync([inscricao.Id], cancellationToken).ConfigureAwait(false);
        IReadOnlyList<EnvioDeFormulario>? enviados = await EnviosAsync(inscricao, projecao, cancellationToken).ConfigureAwait(false);
        return new ConteudoDaInscricao(inscricao, envelope, arquivos, primeiroEnvio, ComprovanteNaPosicao.NumeroDoUltimo(emissoes.Count))
        {
            FormulariosEnviados = enviados,
        };
    }

    private async Task<IReadOnlyList<EnvioDeFormulario>?> EnviosAsync(
        Inscricao inscricao, ProjecaoDaInscricao projecao, CancellationToken cancellationToken) =>
        projecao.Permite(nameof(InscricaoAdministrativaDto.FormulariosEnviados))
            ? await envios.PorInscricaoAsync(inscricao.ProcessoSeletivoId, inscricao.Id, cancellationToken).ConfigureAwait(false)
            : null;

    private async Task<IReadOnlyList<ArquivoAdministrativoDto>> ArquivosAsync(
        Guid inscricaoId, ConfiguracaoPublicada configuracao, CancellationToken cancellationToken)
    {
        IReadOnlyList<ApresentacaoDeDocumento> apresentacoes = await documentos.ListarApresentacoesDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ArquivoDaApresentacao> arquivos = await documentos.ListarArquivosDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        return ArquivosAdministrativos.Montar(apresentacoes, arquivos, configuracao);
    }

    private async Task<DateTimeOffset?> PrimeiroEnvioAsync(Guid inscricaoId, ProjecaoDaInscricao projecao, CancellationToken cancellationToken)
    {
        if (!projecao.Permite(nameof(InscricaoAdministrativaDto.EnviadaEm)))
        {
            return null;
        }
        IReadOnlyDictionary<Guid, DateTimeOffset> primeiros = await comprovantes.ObterPrimeirosEnviosAsync([inscricaoId], cancellationToken).ConfigureAwait(false);
        return primeiros.TryGetValue(inscricaoId, out DateTimeOffset primeiro) ? primeiro : null;
    }
}
