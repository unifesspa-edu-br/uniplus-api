namespace Unifesspa.UniPlus.Selecao.Application.Services.ConvocadosDaBiopsicossocial;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê as chamadas do processo que têm convocados para a avaliação biopsicossocial: já publicadas, com a avaliação na versão do edital que
/// seguem e com alguém convocado em modalidade que ela atende. Não confere acesso: quem chama já autorizou.
/// </summary>
public sealed class ChamadasDaBiopsicossocial(IChamadasPublicadasReader publicadas, ConfiguracaoVigenteDoProcesso configuracoes,
    IConvocacaoReader convocacoes, TimeProvider relogio)
{
    /// <summary>As chamadas, na ordem do número.</summary>
    internal async Task<IReadOnlyList<ChamadaDaBiopsicossocial>> DoProcessoAsync(Guid processoId, CancellationToken cancellationToken) =>
        await LerAsync(processoId, static _ => true, cancellationToken).ConfigureAwait(false);

    /// <summary>A chamada, ou nula quando ela não é do processo ou não está entre as que têm convocados para a avaliação.</summary>
    internal async Task<ChamadaDaBiopsicossocial?> ObterAsync(Guid processoId, Guid chamadaId, CancellationToken cancellationToken) =>
        (await LerAsync(processoId, chamada => chamada.ChamadaId == chamadaId, cancellationToken).ConfigureAwait(false)).SingleOrDefault();

    private async Task<ChamadaDaBiopsicossocial[]> LerAsync(
        Guid processoId, Func<ChamadaPublicadaView, bool> pedida, CancellationToken cancellationToken)
    {
        DateTimeOffset agora = relogio.GetUtcNow();
        ChamadaPublicadaView[] chamadas = [.. (await publicadas.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false))
            .Where(chamada => pedida(chamada) && chamada.PublicadaEm <= agora)];
        List<ChamadaDaBiopsicossocial> comAAvaliacao = [];
        foreach (IGrouping<Guid, ChamadaPublicadaView> daVersao in chamadas.GroupBy(static chamada => chamada.VersaoConfiguracaoId))
        {
            ConfiguracaoVigente versao = await VersaoAsync(processoId, daVersao.Key, cancellationToken).ConfigureAwait(false);
            comAAvaliacao.AddRange(daVersao.Select(chamada => Analises(chamada, versao)).Where(static analises => analises.Length > 0)
                .Select(analises => new ChamadaDaBiopsicossocial(processoId, analises)));
        }

        return await ComConvocadosAsync(comAAvaliacao, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ConfiguracaoVigente> VersaoAsync(Guid processoId, Guid versaoId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> lida = await configuracoes.LerDaVersaoAsync(processoId, versaoId, cancellationToken).ConfigureAwait(false);
        return lida.IsSuccess ? lida.Value!
            : throw new InvalidOperationException($"A versão do edital que a chamada segue não pôde ser lida ({lida.Error!.Code}).");
    }

    private static AnaliseNaChamada[] Analises(ChamadaPublicadaView chamada, ConfiguracaoVigente versao) =>
        [.. AnalisesDaChamada.Na(versao, chamada.FaseChave).Analises.Where(static analise => analise.EhBiopsicossocial)
            .Select(analise => new AnaliseNaChamada(chamada, versao, analise))];

    private async Task<ChamadaDaBiopsicossocial[]> ComConvocadosAsync(
        List<ChamadaDaBiopsicossocial> chamadas, CancellationToken cancellationToken)
    {
        if (chamadas.Count == 0) return [];
        ILookup<Guid, string> modalidades = (await convocacoes
                .DasChamadasAsync([.. chamadas.Select(static chamada => chamada.Id)], cancellationToken).ConfigureAwait(false))
            .ToLookup(static convocacao => convocacao.ChamadaId, static convocacao => convocacao.GrupoDeVagasDeOrigem.ModalidadeCodigo);
        return [.. chamadas.Where(chamada => modalidades[chamada.Id].Distinct(StringComparer.Ordinal)
                .Any(modalidade => chamada.Analises.Any(daChamada => daChamada.Analise.Atende(modalidade))))
            .OrderBy(static chamada => chamada.Numero).ThenBy(static chamada => chamada.Id)];
    }
}
