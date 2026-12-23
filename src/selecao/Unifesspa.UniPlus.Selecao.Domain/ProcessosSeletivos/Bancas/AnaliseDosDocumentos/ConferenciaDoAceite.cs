namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Confere o motivo favorável e o texto do aceite, que são do parecer inteiro: obrigatórios quando todos os documentos são aceitos e
/// proibidos quando algum não é.
/// </summary>
/// <remarks>
/// Enquanto falta decidir algum documento e nenhum foi recusado, não se sabe se o aceite cabe: nada é cobrado nem proibido, mas o
/// motivo e o texto informados são conferidos.
/// </remarks>
internal static class ConferenciaDoAceite
{
    private const string CampoDoMotivo = "motivoFavoravelId";
    private const string CampoDoTexto = "textoDoAceite";

    private enum ConjuntoDasDecisoes
    {
        Incompleto = 0,
        TodosAceitos = 1,
        ComItemNaoAceito = 2,
    }

    internal static IReadOnlyList<FieldError> Conferir(
        ParecerInformado parecer, IReadOnlyList<ItemDaAnalise> itens, IReadOnlyCollection<MotivoDoParecer> motivos)
    {
        ConjuntoDasDecisoes decisoes = Resumir(parecer.Itens, itens);

        return
        [
            .. DoMotivo(parecer.MotivoFavoravelId, decisoes, motivos).Select(static recusa => new FieldError(CampoDoMotivo, recusa)),
            .. DoTexto(TextoDoParecer.DaExplicacao(parecer.TextoDoAceite), decisoes).Select(static recusa => new FieldError(CampoDoTexto, recusa)),
        ];
    }

    private static IEnumerable<DomainError> DoMotivo(
        Guid? motivoId, ConjuntoDasDecisoes decisoes, IReadOnlyCollection<MotivoDoParecer> motivos)
    {
        if (motivoId is not { } informado)
        {
            return decisoes is ConjuntoDasDecisoes.TodosAceitos ? [ParecerDaBancaErrors.MotivoFavoravelNaoInformado()] : [];
        }

        bool disponivel = motivos.Contains(new MotivoDoParecer(informado, SentidoDoMotivo.Favoravel));
        return disponivel ? QuandoNaoCabe(decisoes) : [ParecerDaBancaErrors.MotivoInvalido(), .. QuandoNaoCabe(decisoes)];
    }

    private static IEnumerable<DomainError> DoTexto(TextoDoParecer texto, ConjuntoDasDecisoes decisoes)
    {
        if (!texto.Informado)
        {
            return decisoes is ConjuntoDasDecisoes.TodosAceitos ? [ParecerDaBancaErrors.TextoDoAceiteNaoInformado()] : [];
        }

        return [.. texto.Recusas, .. QuandoNaoCabe(decisoes)];
    }

    private static IReadOnlyList<DomainError> QuandoNaoCabe(ConjuntoDasDecisoes decisoes) =>
        decisoes is ConjuntoDasDecisoes.ComItemNaoAceito ? [ParecerDaBancaErrors.AceiteComItemNaoAceito()] : [];

    private static ConjuntoDasDecisoes Resumir(IReadOnlyList<DecisaoInformada> decisoes, IReadOnlyList<ItemDaAnalise> itens)
    {
        ILookup<Guid?, ResultadoDoItemDoParecer?> porItem = decisoes.ToLookup(
            static decisao => decisao.ItemId, static decisao => decisao.ResultadoReconhecido);
        ResultadoDoItemDoParecer?[] resultados = [.. itens.Select(item => ResultadoUnico(porItem[item.ItemId]))];

        if (resultados.Contains(ResultadoDoItemDoParecer.NaoAceito))
        {
            return ConjuntoDasDecisoes.ComItemNaoAceito;
        }

        return resultados.All(static resultado => resultado is ResultadoDoItemDoParecer.Aceito)
            ? ConjuntoDasDecisoes.TodosAceitos
            : ConjuntoDasDecisoes.Incompleto;
    }

    // Decisões repetidas e diferentes para o mesmo documento não dizem qual vale.
    private static ResultadoDoItemDoParecer? ResultadoUnico(IEnumerable<ResultadoDoItemDoParecer?> resultados)
    {
        ResultadoDoItemDoParecer?[] distintos = [.. resultados.Distinct()];
        return distintos.Length == 1 ? distintos[0] : null;
    }
}
