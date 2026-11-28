namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Lê do catálogo de termos as versões que o documento cita pelo código do termo e pelo número, numa só consulta para o documento
/// inteiro, e não uma por termo. O par que o catálogo não tem fica de fora, sem falha: quem recusa a citação é a leitura do domínio.
/// O documento sem termo não consulta o catálogo.
/// </summary>
public sealed class LeituraDasVersoesDeTermoCitadas(ITermoConsentimentoReader termos)
{
    internal async Task<IReadOnlyDictionary<(string Codigo, int Numero), VersaoTermoEscolhida>> LerAsync(
        IReadOnlyList<(string Codigo, int Numero)> citadas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(citadas);

        if (citadas.Count == 0)
        {
            return new Dictionary<(string Codigo, int Numero), VersaoTermoEscolhida>();
        }

        IReadOnlyList<VersaoTermoConsentimentoView> vivas = await termos
            .ListarVersoesPorCodigoENumeroAsync(citadas, cancellationToken)
            .ConfigureAwait(false);

        return vivas.ToDictionary(static versao => (versao.Codigo, versao.Numero), static versao => VersaoDoTermoNoCatalogo.Escolhida(versao));
    }
}
