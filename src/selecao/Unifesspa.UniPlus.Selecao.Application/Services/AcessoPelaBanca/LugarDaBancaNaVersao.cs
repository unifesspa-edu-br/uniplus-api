namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using BancaResolvida = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;

/// <summary>
/// Confere se a banca está no lugar informado (fase e etapa) numa versão publicada da configuração do processo, com a mesma
/// regra com que o ato do INEP resolve a banca. A mesma versão é lida uma só vez por requisição, mesmo quando a decisão
/// confere mais de uma verificação.
/// </summary>
public sealed class LugarDaBancaNaVersao(ConfiguracaoVigenteDoProcesso configuracoes)
{
    private readonly Dictionary<(Guid ProcessoId, Guid VersaoId), IReadOnlyDictionary<Guid, BancaResolvida>?> _bancasPorVersao = [];

    /// <summary>
    /// Se a versão é do processo e nela a banca está na fase e na etapa dos vínculos. A versão que não existe ou é de outro
    /// processo não tem banca. A versão que existe e não pôde ser lida não é ausência: interrompe como erro do sistema.
    /// </summary>
    /// <exception cref="InvalidOperationException">A versão existe e a configuração congelada nela não pôde ser lida.</exception>
    public async Task<bool> EstaNoLugarAsync(
        Guid processoId, Guid versaoConfiguracaoId, VinculosDaBanca banca, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(banca);

        IReadOnlyDictionary<Guid, BancaResolvida>? bancas = await BancasDaVersaoAsync(processoId, versaoConfiguracaoId, cancellationToken)
            .ConfigureAwait(false);

        return bancas is not null &&
            bancas.TryGetValue(banca.BancaId, out BancaResolvida? resolvida) &&
            resolvida.FaseId == banca.FaseId &&
            resolvida.EtapaId == banca.EtapaId;
    }

    private async Task<IReadOnlyDictionary<Guid, BancaResolvida>?> BancasDaVersaoAsync(
        Guid processoId, Guid versaoConfiguracaoId, CancellationToken cancellationToken)
    {
        if (_bancasPorVersao.TryGetValue((processoId, versaoConfiguracaoId), out IReadOnlyDictionary<Guid, BancaResolvida>? lidas))
        {
            return lidas;
        }

        Result<ConfiguracaoVigente> versao = await configuracoes
            .LerDaVersaoAsync(processoId, versaoConfiguracaoId, cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyDictionary<Guid, BancaResolvida>? bancas = versao.IsSuccess
            ? BancasResolvidasDaConfiguracao.Das(versao.Value!.Configuracao)
            : AusenciaOuFalhaDeLeitura(versao.Error!);

        _bancasPorVersao[(processoId, versaoConfiguracaoId)] = bancas;
        return bancas;
    }

    private static IReadOnlyDictionary<Guid, BancaResolvida>? AusenciaOuFalhaDeLeitura(DomainError erro) =>
        string.Equals(erro.Code, AcessoAoProcesso.NaoEncontrado().Code, StringComparison.Ordinal)
            ? null
            : throw new InvalidOperationException($"A configuração da versão existe e não pôde ser lida ({erro.Code}).");
}
