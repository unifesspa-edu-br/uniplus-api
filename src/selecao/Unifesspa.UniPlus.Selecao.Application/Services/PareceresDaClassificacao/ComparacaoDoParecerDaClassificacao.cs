namespace Unifesspa.UniPlus.Selecao.Application.Services.PareceresDaClassificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Diz quais inscrições já têm, valendo para o cálculo, um parecer com o conteúdo do pedido.</summary>
internal sealed class ComparacaoDoParecerDaClassificacao(ComparacaoDoParecer comparacaoDoTexto)
{
    internal async Task<IReadOnlySet<Guid>> RepetidasAsync(
        PedidoDoParecer pedido, CalculoDaClassificacao calculo, IEnumerable<ParecerVigenteDaClassificacao> vigentes, CancellationToken ct)
    {
        Result<ItensDoEditalDescumpridos> itens = ItensDoEditalDescumpridos.Criar(pedido.ItensDescumpridos);
        if (itens.IsFailure || TextoComplementarDoParecer.RecusaDoConteudo(pedido.TextoComplementar) is not null)
            return new HashSet<Guid>();
        Dictionary<Guid, SentidoDoMotivo> sentidos = calculo.Inscricoes.ToDictionary(static i => i.InscricaoId, static i => i.Sentido);
        ParecerDaClassificacao[] iguais = [.. PareceresQueValem.Para(calculo, vigentes).Values
            .Where(parecer => parecer.TemOMesmoSentidoMotivoEItens(sentidos[parecer.InscricaoId], pedido.MotivoId, itens.Value!)
                && parecer.TextoComplementar is null == pedido.TextoComplementar is null)];
        return pedido.TextoComplementar is null
            ? iguais.Select(static parecer => parecer.InscricaoId).ToHashSet()
            : await ComOMesmoTextoAsync(TextoSensivel.Criar(pedido.TextoComplementar), iguais, ct).ConfigureAwait(false);
    }

    // Os pareceres de um mesmo pedido guardam a mesma cifra: decifrar cada uma só uma vez evita uma chamada por inscrição ao serviço de cifra.
    private async Task<IReadOnlySet<Guid>> ComOMesmoTextoAsync(TextoSensivel texto, ParecerDaClassificacao[] pareceres, CancellationToken ct)
    {
        HashSet<Guid> repetidas = [];
        foreach (IGrouping<string, ParecerDaClassificacao> mesmaCifra in pareceres.GroupBy(static p => Convert.ToBase64String(p.TextoComplementar!.ParaBytes())))
        {
            if (await comparacaoDoTexto.MesmoTextoAsync(texto, mesmaCifra.First().TextoComplementar!, ct).ConfigureAwait(false))
                repetidas.UnionWith(mesmaCifra.Select(static parecer => parecer.InscricaoId));
        }
        return repetidas;
    }
}
