namespace Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// O processo no comprovante: o nome e a unidade administradora são as cópias congeladas na criação dele, e o identificador
/// legível é o da versão que dá o texto ao comprovante.
/// </summary>
internal static class ProcessoDoComprovante
{
    public static async Task<ProcessoNoComprovanteDto> LerAsync(
        IProcessoSeletivoRepository processoSeletivoRepository, Guid processoSeletivoId, EnvelopeReidratado envelope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(processoSeletivoRepository);
        ArgumentNullException.ThrowIfNull(envelope);
        string nome = await processoSeletivoRepository.ObterNomeAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false) ?? string.Empty;
        string unidade = await processoSeletivoRepository.ObterNomeDaUnidadeAdministradoraAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false) ?? string.Empty;

        return new()
        {
            ProcessoSeletivoId = processoSeletivoId,
            NomeDoProcesso = nome,
            IdentificadorDoProcesso = envelope.Configuracao.IdentificadorLegivel?.Valor,
            UnidadeAdministradora = unidade,
        };
    }
}
