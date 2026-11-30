namespace Unifesspa.UniPlus.Configuracao.Application.Mappings;

using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Leituras;

/// <summary>
/// A quantidade de valores dos dados que as condições citam, lida do catálogo vivo dos dados do candidato: de
/// onde as respostas da Configuração tiram o sentido do rótulo de cada operador. É o ponto único dessa leitura.
/// </summary>
internal static class QuantidadesDoCatalogo
{
    /// <summary>Lê do catálogo só os dados citados, sem repetição.</summary>
    public static async Task<QuantidadesDosDadosCitados> LerAsync(
        IDadoCandidatoRepository repository, IEnumerable<string> dadosCitados, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(dadosCitados);
        string[] codigos = [.. dadosCitados.Distinct(StringComparer.Ordinal)];
        if (codigos.Length == 0)
        {
            return new(new Dictionary<string, QuantidadeDeValores>());
        }

        return new(await repository.ListarQuantidadesPorCodigoAsync(codigos, cancellationToken).ConfigureAwait(false));
    }
}
