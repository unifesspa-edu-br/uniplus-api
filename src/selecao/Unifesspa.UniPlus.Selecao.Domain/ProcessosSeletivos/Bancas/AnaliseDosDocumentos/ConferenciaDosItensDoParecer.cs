namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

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

    /// <summary>A recusa de cada documento que quem decide não pode abrir.</summary>
    internal static IEnumerable<FieldError> SemAcesso(IEnumerable<Guid> itemIds) =>
        itemIds.Select(static item => new FieldError(Lista, ParecerDaBancaErrors.ItemSemAcesso(), Identificadores: Identificar(item)));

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
            .. ItensDoEditalDescumpridos.Criar(decisao.ItensDoEdital, $"{campo}.itensDoEdital").Errors,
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

    private static IReadOnlyList<IdentificadorDoItem> Identificar(Guid itemId) =>
        [new(Lista, itemId.ToString("D", CultureInfo.InvariantCulture))];
}
