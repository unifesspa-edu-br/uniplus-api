namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Services;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Entradas;

/// <summary>
/// Copia do modelo os termos de consentimento. A versão de termo removida do catálogo depois da composição
/// do modelo sai da cópia e volta no relatório; os termos que ficam passam pelo resolvedor da escrita do
/// formulário, contra o universo de dados que o processo coleta e deriva depois da cópia.
/// </summary>
internal sealed class SelecaoDosTermosDoModelo(ITermoConsentimentoReader termoConsentimentoReader, RelatorioDaAplicacaoDoModelo relatorio)
{
    public async Task<TermosSelecionados> SelecionarAsync(IReadOnlyList<TermoExigidoInput> termosDoModelo, CancellationToken cancellationToken)
    {
        IReadOnlyList<VersaoTermoConsentimentoView> versoes = await termoConsentimentoReader
            .ListarVersoesAsync([.. termosDoModelo.Select(static t => t.Termo?.VersaoId).OfType<Guid>().Distinct()], cancellationToken)
            .ConfigureAwait(false);
        Dictionary<Guid, VersaoTermoConsentimentoView> versaoPorId = versoes.ToDictionary(static v => v.VersaoId);
        (List<int?> indices, List<TermoExigidoInput> aCopiar) = SepararOsVigentes(termosDoModelo, versaoPorId);
        return new TermosSelecionados(EscritaDosTermos.Ler(aCopiar), versaoPorId, indices, aCopiar);
    }

    private (List<int?> Indices, List<TermoExigidoInput> ACopiar) SepararOsVigentes(
        IReadOnlyList<TermoExigidoInput> termosDoModelo, Dictionary<Guid, VersaoTermoConsentimentoView> versaoPorId)
    {
        List<int?> indices = [];
        List<TermoExigidoInput> aCopiar = [];
        for (int i = 0; i < termosDoModelo.Count; i++)
        {
            if (VersaoVigente(termosDoModelo[i], versaoPorId))
            {
                indices.Add(i);
                aCopiar.Add(termosDoModelo[i]);
            }
        }

        return (indices, aCopiar);
    }

    public static TermosResolvidos Resolver(
        TermosSelecionados selecionados, ContextoDoCatalogo contexto, IReadOnlySet<string> universoDeDados)
    {
        (List<TermoExigidoFormulario> termos, List<FieldError> errosDosTermos) =
            EscritaDosTermos.Resolver(selecionados.Lidos, contexto, selecionados.VersaoPorId, universoDeDados);
        return new TermosResolvidos(termos, [.. errosDosTermos.Select(e => PosicaoNoModelo.NoModelo(e, "termos", selecionados.IndicesNoModelo))]);
    }

    private bool VersaoVigente(TermoExigidoInput termo, Dictionary<Guid, VersaoTermoConsentimentoView> versaoPorId)
    {
        if (termo.Termo is { VersaoId: { } versaoId, TermoId: { } termoId }
            && versaoPorId.TryGetValue(versaoId, out VersaoTermoConsentimentoView? versao)
            && versao.TermoId == termoId)
        {
            return true;
        }

        relatorio.Descartados.Add(new ParteDescartadaDto(ParteDoModelo.Termo, termo.Codigo, MotivoDoDescarte.VersaoDeTermoRemovida));
        return false;
    }
}

/// <summary>Os termos que entram na cópia, lidos, com as versões do catálogo e o índice de cada termo no modelo.</summary>
internal sealed record TermosSelecionados(
    TermosLidos Lidos,
    IReadOnlyDictionary<Guid, VersaoTermoConsentimentoView> VersaoPorId,
    List<int?> IndicesNoModelo,
    List<TermoExigidoInput> Entradas);

/// <summary>Os termos resolvidos e as recusas, na posição do modelo.</summary>
internal sealed record TermosResolvidos(List<TermoExigidoFormulario> Termos, List<FieldError> Recusas);
