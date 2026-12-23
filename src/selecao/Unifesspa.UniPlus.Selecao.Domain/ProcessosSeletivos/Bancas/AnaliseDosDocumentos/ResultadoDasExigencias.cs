namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O que as decisões sobre os documentos dizem das exigências que contam para o resultado.</summary>
internal enum ResultadoDasExigencias
{
    /// <summary>O resultado ainda depende de documento sem decisão, ou com decisões diferentes.</summary>
    Indefinido = 0,

    TodasAtendidas = 1,

    ComExigenciaNaoAtendida = 2,
}

/// <summary>
/// O único lugar que decide o resultado do cadastro na análise dos documentos: a exigência e o grupo de alternativas contam conforme a
/// consequência declarada ou, sem ela, a obrigatoriedade (UNI-REQ-0070, ADR-0179).
/// </summary>
internal static class CalculoDoResultadoDasExigencias
{
    /// <summary>
    /// Calcula duas vezes, com os documentos sem decisão como aceitos e como não aceitos: o resultado só está definido quando não muda.
    /// </summary>
    internal static ResultadoDasExigencias Calcular(ItensDaAnalise analise, IReadOnlyList<DecisaoInformada> decisoes)
    {
        Dictionary<(Guid ExigenciaId, string? OcorrenciaId), ResultadoDoItemDoParecer?> decididos = PorExigencia(analise.ADecidir, decisoes);
        if (FaltaExigencia(analise, decididos, semDecisao: ResultadoDoItemDoParecer.Aceito))
        {
            return ResultadoDasExigencias.ComExigenciaNaoAtendida;
        }

        return FaltaExigencia(analise, decididos, semDecisao: ResultadoDoItemDoParecer.NaoAceito)
            ? ResultadoDasExigencias.Indefinido
            : ResultadoDasExigencias.TodasAtendidas;
    }

    private static Dictionary<(Guid ExigenciaId, string? OcorrenciaId), ResultadoDoItemDoParecer?> PorExigencia(
        IReadOnlyList<ItemDaAnalise> itens, IReadOnlyList<DecisaoInformada> decisoes)
    {
        ILookup<Guid?, ResultadoDoItemDoParecer?> porItem = decisoes.ToLookup(
            static decisao => decisao.ItemId, static decisao => decisao.ResultadoReconhecido);
        return itens.ToDictionary(static item => (item.ExigenciaId, item.OcorrenciaId), item => ResultadoUnico(porItem[item.ItemId]));
    }

    // Decisões repetidas e diferentes para o mesmo documento não dizem qual vale.
    private static ResultadoDoItemDoParecer? ResultadoUnico(IEnumerable<ResultadoDoItemDoParecer?> resultados)
    {
        ResultadoDoItemDoParecer?[] distintos = [.. resultados.Distinct()];
        return distintos.Length == 1 ? distintos[0] : null;
    }

    // Só indefere a falta de documento que esta banca não aceitou: todo indeferimento tem documento e motivo registrados.
    private static bool FaltaExigencia(ItensDaAnalise analise,
        Dictionary<(Guid ExigenciaId, string? OcorrenciaId), ResultadoDoItemDoParecer?> decididos, ResultadoDoItemDoParecer semDecisao) =>
        analise.Comprovacao.NaoAtendidas((regra, ocorrenciaId, _) => Aceita(analise, decididos, semDecisao, regra, ocorrenciaId))
            .Any(naoAtendida => naoAtendida.ContaParaOResultado() && decididos.Any(item =>
                (item.Value ?? semDecisao) is not ResultadoDoItemDoParecer.Aceito
                && naoAtendida.IncluiAFaltaDe(item.Key.ExigenciaId, item.Key.OcorrenciaId)));

    // Sem item, o documento desta etapa não foi entregue; o de outra etapa vale pelo envio, porque esta banca não o analisa.
    private static bool Aceita(ItensDaAnalise analise, Dictionary<(Guid ExigenciaId, string? OcorrenciaId), ResultadoDoItemDoParecer?> decididos,
        ResultadoDoItemDoParecer semDecisao, RegraDeComprovacao regra, string? ocorrenciaId)
    {
        DocumentoExigido exigencia = regra.DocumentoExigido!;
        if (decididos.TryGetValue((exigencia.Id, ocorrenciaId), out ResultadoDoItemDoParecer? decidido))
        {
            return (decidido ?? semDecisao) is ResultadoDoItemDoParecer.Aceito;
        }

        return exigencia.ExigidoNaEtapaId != analise.EtapaDaBancaId && analise.Comprovacao.Apresentada(regra, ocorrenciaId);
    }
}
