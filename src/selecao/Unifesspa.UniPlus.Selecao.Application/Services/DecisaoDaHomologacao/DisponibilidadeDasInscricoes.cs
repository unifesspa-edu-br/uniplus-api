namespace Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record InscricaoDoPedido(int Posicao, ResumoDaInscricaoDoProcesso Resumo);
internal sealed record InscricoesDisponiveis(IReadOnlyList<InscricaoDoPedido> Disponiveis, IReadOnlyList<FieldError> Recusas);

internal sealed class DisponibilidadeDasInscricoes(InscricoesDaApuracao inscricoes, IComprovanteDaInscricaoRepository comprovantes)
{
    internal async Task<InscricoesDisponiveis> SelecionarAsync(Guid processoId, FiltroDeModalidades filtroDaBanca, IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        SelecaoDasInscricoes selecao = await inscricoes.SelecionarComRecusasAsync(processoId, ids, ct).ConfigureAwait(false);
        Dictionary<Guid, ResumoDaInscricaoDoProcesso> encontrados = selecao.Resumos.ToDictionary(r => r.Id);
        IReadOnlyDictionary<Guid, CodigosDeModalidadeDaInscricao> modalidades = filtroDaBanca.Declarado
            ? await comprovantes.ObterModalidadesDoComprovanteMaisRecenteAsync([.. encontrados.Keys], ct).ConfigureAwait(false)
            : new Dictionary<Guid, CodigosDeModalidadeDaInscricao>();
        return Avaliar(ids, encontrados, modalidades, filtroDaBanca);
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
            if (encontrados.TryGetValue(ids[i], out ResumoDaInscricaoDoProcesso? resumo) && (!filtro.Declarado ||
                (modalidades.TryGetValue(ids[i], out CodigosDeModalidadeDaInscricao? codigos) && filtro.AlcancaInscricao(codigos))))
                disponiveis.Add(new(i, resumo));
            else recusas.Add(new FieldError($"inscricaoIds[{i}]", new DomainError(ParecerDaInscricaoErrorCodes.InscricaoNaoDisponivel,
                "A inscrição não está disponível para este parecer.")));
        }
        return new(disponiveis, recusas);
    }
}
