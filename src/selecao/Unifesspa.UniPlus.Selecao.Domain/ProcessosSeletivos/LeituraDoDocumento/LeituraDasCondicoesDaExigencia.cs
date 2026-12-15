namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// As condições que tornam a exigência aplicável: cada alternativa é uma cláusula, e as condições dela valem juntas. Confere só a forma
/// de cada condição, com a fábrica de domínio, e acumula as recusas de todas, cada uma na posição da alternativa e da condição. O dado
/// que a condição cita ser do vocabulário do processo é conferido antes de congelar, e não aqui.
/// </summary>
internal static class LeituraDasCondicoesDaExigencia
{
    internal const string CampoDasCondicoes = "condicoes";
    internal const string CampoDoDado = "codigoDoDado";


    internal static ParteLida<IReadOnlyList<CondicaoGatilho>> Ler(IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? alternativas)
    {
        if (alternativas is null) return ParteLida<IReadOnlyList<CondicaoGatilho>>.Montada([]);
        if (alternativas.Count == 0) return ParteLida<IReadOnlyList<CondicaoGatilho>>.Recusada([LeituraDasCondicoesDoItem.RecusaDasAlternativasVazias(CampoDasCondicoes)]);
        (CondicaoGatilho? Condicao, FieldError[] Recusas)[] lidas =
        [
            .. alternativas.SelectMany((alternativa, clausula) => alternativa.Select((condicao, posicao) => Condicao(clausula, posicao, condicao))),
        ];
        FieldError[] recusas = [.. lidas.SelectMany(static lida => lida.Recusas)];

        return recusas.Length > 0
            ? ParteLida<IReadOnlyList<CondicaoGatilho>>.Recusada(recusas)
            : ParteLida<IReadOnlyList<CondicaoGatilho>>.Montada([.. lidas.Select(static lida => lida.Condicao!)]);
    }

    private static (CondicaoGatilho? Condicao, FieldError[] Recusas) Condicao(int clausula, int posicao, CondicaoSobreDadoNoDocumento citada)
    {
        (CondicaoDnf? lida, FieldError[] recusas) = LeituraDasCondicoesDoItem.LerComparacao(citada, $"{CampoDasCondicoes}[{clausula}][{posicao}]");
        return recusas.Length > 0 ? (null, recusas) : (CondicaoGatilho.Criar(clausula, lida!.Dado, lida.Operador, lida.Valor).Value, []);
    }

}
