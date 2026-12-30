namespace Unifesspa.UniPlus.Selecao.Application.Services.MotivoDaEliminacao;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class TextoDoMotivo(IMotivoDeDecisaoDoProcessoRepository motivos)
{
    internal async Task<IReadOnlyDictionary<Guid, EliminacaoPorParecer>> LerAsync(
        OcorrenciaDoItemDoEdital item, int versao, IEnumerable<ParecerDaClassificacao> pareceres, CancellationToken cancellationToken)
    {
        IReadOnlyList<MotivoDeDecisaoDoProcesso> publicados = await motivos.ListarDaVersaoPublicadaAsync(
            item.ProcessoSeletivoId, versao, cancellationToken).ConfigureAwait(false) ?? [];
        LugarDaDecisao? lugar = LugarDaDecisao.DoItemDoEdital(item.ItemDoEdital);
        MotivoDeDecisaoDoProcesso[] doItem = [.. publicados.Where(motivo => motivo.Tipo == TipoMotivoDeDecisao.Classificacao && motivo.Lugar == lugar)];
        return pareceres.ToDictionary(static parecer => parecer.InscricaoId, parecer => De(parecer, doItem));
    }

    private static EliminacaoPorParecer De(ParecerDaClassificacao parecer, MotivoDeDecisaoDoProcesso[] doItem) => new(
        doItem.FirstOrDefault(motivo => motivo.MotivoDeDecisaoOrigemId == parecer.MotivoId)?.Descricao
            ?? throw new InvalidOperationException("O motivo de um parecer não está na versão publicada que o cálculo usou."),
        [.. parecer.ItensDescumpridos.OrderBy(static descumprido => descumprido.Ordem).Select(static descumprido => descumprido.Item)]);
}
