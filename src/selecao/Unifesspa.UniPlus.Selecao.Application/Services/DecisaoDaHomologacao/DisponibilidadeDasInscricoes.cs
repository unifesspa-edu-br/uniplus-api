namespace Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record InscricaoDoPedido(int Posicao, ResumoDaInscricaoDoProcesso Resumo);
internal sealed record InscricoesDisponiveis(IReadOnlyList<InscricaoDoPedido> Disponiveis, IReadOnlyList<FieldError> Recusas);

internal sealed class DisponibilidadeDasInscricoes(InscricoesDaApuracao inscricoes, AlcanceDaBancaNasInscricoes alcance)
{
    internal async Task<InscricoesDisponiveis> SelecionarAsync(Guid processoId, FiltroDeModalidades filtroDaBanca, IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        SelecaoDasInscricoes selecao = await inscricoes.SelecionarComRecusasAsync(processoId, ids, ct).ConfigureAwait(false);
        Dictionary<Guid, ResumoDaInscricaoDoProcesso> encontrados = selecao.Resumos.ToDictionary(r => r.Id);
        IReadOnlyDictionary<Guid, CodigosDeModalidadeDaInscricao> modalidades = await alcance.ModalidadesAsync(filtroDaBanca, [.. encontrados.Keys], ct).ConfigureAwait(false);
        return Avaliar(ids, encontrados, modalidades, filtroDaBanca);
    }

    /// <summary>O mesmo, com o filtro de modalidades que a versão dá à banca do ato.</summary>
    internal Task<InscricoesDisponiveis> SelecionarAsync(
        Guid processoId, ConfiguracaoVigente versao, AtoAutorizadoDaBanca ato, IReadOnlyList<Guid> ids, CancellationToken ct) =>
        SelecionarAsync(processoId, AlcanceDaBancaNasInscricoes.FiltroDa(versao, ato)
            ?? throw new InvalidOperationException("A banca do ato não está na versão que o autorizou."), ids, ct);

    /// <summary>
    /// Das inscrições informadas, as que a banca do ato alcança na versão. Quem lê um cálculo da classificação para a banca lê só essas, e a
    /// resposta não diz nada sobre as outras.
    /// </summary>
    internal async Task<IReadOnlyCollection<Guid>> AlcancadasPelaBancaAsync(
        Guid processoId, ConfiguracaoVigente versao, AtoAutorizadoDaBanca ato, IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0)
            return [];
        InscricoesDisponiveis selecionadas = await SelecionarAsync(processoId, versao, ato, ids, ct).ConfigureAwait(false);
        return [.. selecionadas.Disponiveis.Select(static inscricao => inscricao.Resumo.Id)];
    }

    private static InscricoesDisponiveis Avaliar(IReadOnlyList<Guid> ids, Dictionary<Guid, ResumoDaInscricaoDoProcesso> encontrados,
        IReadOnlyDictionary<Guid, CodigosDeModalidadeDaInscricao> modalidades, FiltroDeModalidades filtro)
    {
        List<InscricaoDoPedido> disponiveis = [];
        List<FieldError> recusas = [];
        HashSet<Guid> vistos = [];
        for (int i = 0; i < ids.Count; i++)
        {
            if (!vistos.Add(ids[i])) continue;
            if (encontrados.TryGetValue(ids[i], out ResumoDaInscricaoDoProcesso? resumo) && AlcanceDaBancaNasInscricoes.Alcanca(filtro, modalidades, ids[i]))
                disponiveis.Add(new(i, resumo));
            else recusas.Add(new FieldError($"inscricaoIds[{i}]", ErrosDeParecerDaInscricao.InscricaoNaoDisponivel));
        }
        return new(disponiveis, recusas);
    }
}
