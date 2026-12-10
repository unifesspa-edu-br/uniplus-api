namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// Compara o que a versão nova vai congelar de um dado já coletado com o que as versões publicadas
/// congelaram (UNI-REQ-0144): os itens e campos de grupo, o metadado dos dados citados em gatilhos de documentos ou não coletados e a
/// operação de cada agregado, que o handler resolve do catálogo na hora de congelar. A comparação é sempre contra o que a versão nova
/// congelaria, nunca contra o catálogo vivo: edição do catálogo que a versão nova não congela não
/// recusa a retificação.
/// </summary>
internal static class ConferenciaDosEixosDosDadosColetados
{
    /// <summary>O que a versão reidratada congelou, no formato que a comparação usa.</summary>
    public static EixosDeVersaoPublicada DaVersao(EnvelopeReidratado versao)
    {
        ArgumentNullException.ThrowIfNull(versao);
        return Congelado(versao.DadosDeCatalogo.MetadadosDadosCongelados, versao.DadosDeCatalogo.AgregadosDosGrupos!);
    }

    /// <summary>Uma causa por eixo trocado de cada item, na ordem recebida, depois por metadado e por operação de agregado.</summary>
    public static IReadOnlyList<FieldError> Conferir(
        DadosDasVersoesPublicadas publicadas,
        IEnumerable<ItemNoDocumento> itens,
        IReadOnlyDictionary<string, MetadadoDadoCongelado>? metadados,
        IReadOnlyList<DefinicaoAgregado> agregados)
    {
        ArgumentNullException.ThrowIfNull(publicadas);
        ArgumentNullException.ThrowIfNull(itens);
        ArgumentNullException.ThrowIfNull(agregados);

        EixosDeVersaoPublicada novo = Congelado(metadados, agregados);
        return
        [
            .. RecusasDosItens(publicadas.EixosDosItens, itens),
            .. publicadas.EixosCongeladosTrocados(novo.Metadados, novo.OperacaoDosAgregados).Select(static troca => new FieldError(null, troca.ParaErro())),
        ];
    }

    private static IEnumerable<FieldError> RecusasDosItens(
        IReadOnlyDictionary<string, IReadOnlyCollection<EixosDoItemCongelado>> publicados, IEnumerable<ItemNoDocumento> itens)
    {
        foreach (ItemNoDocumento atual in itens)
        {
            if (publicados.TryGetValue(atual.Item.DadoCodigo, out IReadOnlyCollection<EixosDoItemCongelado>? eixos))
            {
                foreach (TrocaDeEixo troca in EixosDoItemCongelado.Trocas(atual.Item.DadoCodigo, eixos, EixosDoItemCongelado.De(atual.Item)))
                {
                    yield return new FieldError(atual.Caminho, troca.ParaErro());
                }
            }
        }
    }

    private static EixosDeVersaoPublicada Congelado(
        IReadOnlyDictionary<string, MetadadoDadoCongelado>? metadados, IReadOnlyList<DefinicaoAgregado> agregados) =>
        new(
            (metadados ?? new Dictionary<string, MetadadoDadoCongelado>()).ToDictionary(
                static par => par.Key,
                static par => new EixosDoMetadadoCongelado(par.Value.Dominio, par.Value.Cardinalidade, par.Value.PontoResolucao),
                StringComparer.Ordinal),
            agregados.ToDictionary(static a => a.Codigo, static a => a.Operacao.Codigo(), StringComparer.Ordinal));
}
