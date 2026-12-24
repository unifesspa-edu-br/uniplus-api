namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Confere as decisões por documento: primeiro cada decisão, na posição em que foi enviada, e depois os documentos do cadastro que
/// ficaram sem decisão ou que quem avalia não pode abrir.
/// </summary>
/// <remarks>
/// Só deixa de rodar a conferência que depende de um dado recusado: o documento desconhecido não conta como repetido nem diz que datas
/// pede, e sem um resultado válido não se sabe se o motivo, o texto e as datas são obrigatórios. O que foi informado é sempre conferido.
/// </remarks>
internal static class ConferenciaDosItensDoParecer
{
    /// <summary>O máximo de itens do edital citados em um documento.</summary>
    internal const int MaximoDeItensDoEdital = 20;

    private const string Lista = "itens";

    internal static IReadOnlyList<FieldError> Conferir(
        IReadOnlyList<DecisaoInformada> decisoes,
        IReadOnlyList<ItemDaAnalise> itens,
        IReadOnlyCollection<Guid> itensSemAcesso,
        IReadOnlyCollection<MotivoDoParecer> motivos)
    {
        HashSet<Guid> decididos = [];
        FieldError[] dasDecisoes = [.. decisoes.SelectMany(
            (decisao, posicao) => DaDecisao(decisao, $"{Lista}[{posicao}]", decididos, itens, motivos))];

        return
        [
            .. dasDecisoes,
            .. DosItens(itens.Where(item => !decididos.Contains(item.ItemId)), ParecerDaBancaErrors.ItemSemDecisao()),
            .. DosItens(itens.Where(item => itensSemAcesso.Contains(item.ItemId)), ParecerDaBancaErrors.ItemSemAcesso()),
        ];
    }

    private static IEnumerable<FieldError> DosItens(IEnumerable<ItemDaAnalise> recusados, DomainError recusa) =>
        recusados.Select(item => new FieldError(Lista, recusa, Identificadores: Identificar(item.ItemId)));

    private static IEnumerable<FieldError> DaDecisao(
        DecisaoInformada decisao,
        string campo,
        HashSet<Guid> decididos,
        IReadOnlyList<ItemDaAnalise> itens,
        IReadOnlyCollection<MotivoDoParecer> motivos)
    {
        FieldError[] recusas =
        [
            .. DoDocumento(decisao.ItemId, $"{campo}.itemId", decididos, itens),
            .. DoResultado(decisao, $"{campo}.resultado"),
            .. DoMotivo(decisao, $"{campo}.motivoId", motivos),
            .. DaFundamentacaoNoAceite(decisao, campo),
            .. DoTexto(decisao, $"{campo}.texto"),
            .. DosItensDoEdital(
                decisao.ItensDoEdital ?? [], $"{campo}.itensDoEdital", ParecerDaBancaErrors.ItensDoEditalAcimaDoLimite()),
            .. ConferenciaDasDatasDoItem.Conferir(decisao, itens.FirstOrDefault(item => item.ItemId == decisao.ItemId), campo),
        ];

        return decisao.ItemId is { } itemId ? recusas.Select(recusa => recusa with { Identificadores = Identificar(itemId) }) : recusas;
    }

    private static IEnumerable<FieldError> DoDocumento(Guid? itemId, string campo, HashSet<Guid> decididos, IReadOnlyList<ItemDaAnalise> itens)
    {
        if (itemId is not { } informado)
        {
            return [new(campo, ParecerDaBancaErrors.DocumentoNaoInformado())];
        }

        if (!itens.Any(item => item.ItemId == informado))
        {
            return [new(campo, ParecerDaBancaErrors.ItemDesconhecido())];
        }

        return decididos.Add(informado) ? [] : [new(campo, ParecerDaBancaErrors.ItemRepetido())];
    }

    private static IEnumerable<FieldError> DoResultado(DecisaoInformada decisao, string campo)
    {
        if (string.IsNullOrWhiteSpace(decisao.Resultado))
        {
            return [new(campo, ParecerDaBancaErrors.ResultadoNaoInformado())];
        }

        return decisao.ResultadoReconhecido is null ? [new(campo, ParecerDaBancaErrors.ResultadoInvalido())] : [];
    }

    private static IEnumerable<FieldError> DoMotivo(DecisaoInformada decisao, string campo, IReadOnlyCollection<MotivoDoParecer> motivos)
    {
        if (decisao.MotivoId is { } motivoId)
        {
            return motivos.Contains(new MotivoDoParecer(motivoId, SentidoDoMotivo.Desfavoravel))
                ? []
                : [new(campo, ParecerDaBancaErrors.MotivoInvalido())];
        }

        return decisao.ResultadoReconhecido is ResultadoDoItemDoParecer.NaoAceito ? [new(campo, ParecerDaBancaErrors.MotivoNaoInformado())] : [];
    }

    private static IEnumerable<FieldError> DaFundamentacaoNoAceite(DecisaoInformada decisao, string campo)
    {
        bool temFundamentacao = decisao.MotivoId is not null || !string.IsNullOrWhiteSpace(decisao.Texto) || decisao.ItensDoEdital is { Count: > 0 };

        return temFundamentacao && decisao.ResultadoReconhecido is ResultadoDoItemDoParecer.Aceito
            ? [new(campo, ParecerDaBancaErrors.ItemAceitoComFundamentacao())]
            : [];
    }

    private static IEnumerable<FieldError> DoTexto(DecisaoInformada decisao, string campo)
    {
        TextoDoParecer texto = TextoDoParecer.DaExplicacao(decisao.Texto);
        if (!texto.Informado && decisao.ResultadoReconhecido is ResultadoDoItemDoParecer.NaoAceito)
        {
            return [new(campo, ParecerDaBancaErrors.TextoNaoInformado())];
        }

        return texto.Recusas.Select(recusa => new FieldError(campo, recusa));
    }

    /// <summary>As recusas dos itens do edital citados, cada uma na posição do item.</summary>
    /// <param name="itensDoEdital">Os itens como foram enviados.</param>
    /// <param name="campo">O campo que as recusas apontam.</param>
    /// <param name="acimaDoLimite">A recusa de citar mais itens que o máximo, que diz a que o limite se aplica.</param>
    internal static FieldError[] DosItensDoEdital(IReadOnlyList<string?> itensDoEdital, string campo, DomainError acimaDoLimite)
    {
        HashSet<string> citados = new(StringComparer.Ordinal);
        FieldError[] deCadaItem = [.. itensDoEdital.SelectMany((item, posicao) =>
            DoItemDoEdital(TextoDoParecer.DoItemDoEdital(item), citados).Select(recusa => new FieldError($"{campo}[{posicao}]", recusa)))];

        return itensDoEdital.Count > MaximoDeItensDoEdital
            ? [new(campo, acimaDoLimite), .. deCadaItem]
            : deCadaItem;
    }

    private static IReadOnlyList<DomainError> DoItemDoEdital(TextoDoParecer item, HashSet<string> citados)
    {
        if (!item.Informado)
        {
            return [ParecerDaBancaErrors.ItemDoEditalNaoInformado()];
        }

        return citados.Add(item.Valor) ? item.Recusas : [.. item.Recusas, ParecerDaBancaErrors.ItemDoEditalRepetido()];
    }

    private static IReadOnlyList<IdentificadorDoItem> Identificar(Guid itemId) =>
        [new(Lista, itemId.ToString("D", CultureInfo.InvariantCulture))];
}
