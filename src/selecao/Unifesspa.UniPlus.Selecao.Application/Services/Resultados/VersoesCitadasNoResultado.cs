namespace Unifesspa.UniPlus.Selecao.Application.Services.Resultados;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>As versões publicadas que os resultados de um pedido citam, cada uma lida uma só vez.</summary>
internal sealed class VersoesCitadasNoResultado(
    Guid processoSeletivoId,
    ConfiguracaoVigenteDoProcesso configuracoes,
    IMotivoDeDecisaoDoProcessoRepository motivos,
    IEnumerable<ConfiguracaoVigente> jaLidas)
{
    private readonly Dictionary<Guid, ConfiguracaoVigente> _versoes = jaLidas
        .DistinctBy(static versao => versao.VersaoConfiguracaoId)
        .ToDictionary(static versao => versao.VersaoConfiguracaoId);

    private readonly Dictionary<int, IReadOnlyList<MotivoDeDecisaoDoProcesso>> _motivos = [];

    public async Task<ConfiguracaoVigente> LerAsync(Guid versaoConfiguracaoId, CancellationToken cancellationToken)
    {
        if (_versoes.TryGetValue(versaoConfiguracaoId, out ConfiguracaoVigente? lida))
        {
            return lida;
        }

        Result<ConfiguracaoVigente> resultado = await configuracoes
            .LerDaVersaoAsync(processoSeletivoId, versaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        lida = resultado.IsSuccess ? resultado.Value! : throw DadoAusenteNaVersao.Erro(versaoConfiguracaoId, "a própria configuração");
        _versoes.Add(versaoConfiguracaoId, lida);
        return lida;
    }

    public async Task<IReadOnlyList<MotivoDeDecisaoDoProcesso>> ListarMotivosAsync(ConfiguracaoVigente versao, CancellationToken cancellationToken)
    {
        if (!_motivos.TryGetValue(versao.NumeroDaVersao, out IReadOnlyList<MotivoDeDecisaoDoProcesso>? lidos))
        {
            lidos = await motivos.ListarDaVersaoPublicadaAsync(processoSeletivoId, versao.NumeroDaVersao, cancellationToken).ConfigureAwait(false) ?? [];
            _motivos.Add(versao.NumeroDaVersao, lidos);
        }

        return lidos;
    }
}
