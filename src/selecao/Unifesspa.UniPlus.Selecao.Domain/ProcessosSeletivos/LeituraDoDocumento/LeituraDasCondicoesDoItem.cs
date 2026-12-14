namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Lê a forma das condições do item, preservando alternativas e posições.</summary>
internal static class LeituraDasCondicoesDoItem
{
    internal static ParteLida<PredicadoDnf> Ler(IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? alternativas, string campo)
    {
        if (alternativas is null) return ParteLida<PredicadoDnf>.Ausente;
        List<(int Clausula, CondicaoDnf Condicao)> linhas = [];
        List<FieldError> recusas = [];
        for (int indice = 0; indice < alternativas.Count; indice++)
            LerAlternativa(alternativas[indice], indice, campo, linhas, recusas);
        return recusas.Count > 0 ? ParteLida<PredicadoDnf>.Recusada(recusas)
            : ParteLida<PredicadoDnf>.Montada(PredicadoDnf.CriarDeCondicoesAgrupadas(linhas).Value!);
    }

    private static void LerAlternativa(IReadOnlyList<CondicaoSobreDadoNoDocumento> alternativa, int indice, string campo,
        List<(int Clausula, CondicaoDnf Condicao)> linhas, List<FieldError> recusas)
    {
        string caminho = $"{campo}[{indice}]";
        if (alternativa.Count == 0)
            recusas.Add(new FieldError(caminho, new DomainError("ClausulaDnf.ClausulaVazia", "Uma alternativa deve ter ao menos uma condição.")));
        for (int posicao = 0; posicao < alternativa.Count; posicao++)
        {
            (CondicaoDnf? condicao, FieldError[] erros) = LeituraDasCondicoesDaExigencia.LerComparacao(alternativa[posicao], $"{caminho}[{posicao}]");
            string campoDoValor = $"{caminho}[{posicao}].valor";
            recusas.AddRange(erros.Select(erro => MensagemDoValor(erro, campoDoValor)));
            if (!erros.Any(erro => erro.Field == campoDoValor)
                && RecusaDoValor(alternativa[posicao]) is { } recusa)
                recusas.Add(new FieldError(campoDoValor, recusa));
            else if (condicao is not null) linhas.Add((indice, condicao));
        }
    }

    private static FieldError MensagemDoValor(FieldError erro, string campoDoValor) =>
        erro.Field == campoDoValor && erro.Error.Code == "CondicaoDnf.FormaIncoerenteComOperador"
            && erro.Error.Message != "O valor da condição é obrigatório."
            ? erro with { Error = new DomainError(erro.Error.Code, "Informe um valor compatível com o operador: um valor único ou uma lista de textos não vazios.") }
            : erro;

    private static DomainError? RecusaDoValor(CondicaoSobreDadoNoDocumento citada)
    {
        if (citada.Valor is not { } valor) return null;
        string? mensagem = MensagemDoValorNaoRepresentavel(valor);
        if (mensagem is null && CatalogoDe<Operador>.TentarObter(citada.Operador, out Operador operador)
            && operador is Operador.MaiorIgual or Operador.MenorIgual
            && valor.ValueKind is JsonValueKind.String or JsonValueKind.True or JsonValueKind.False)
            mensagem = "Para este operador, informe um número inteiro.";
        return mensagem is null ? null : new DomainError("CondicaoDnf.FormaIncoerenteComOperador", mensagem);
    }

    private static string? MensagemDoValorNaoRepresentavel(JsonElement valor) => valor.ValueKind switch
    {
        JsonValueKind.Number when !valor.TryGetInt64(out _) => "Informe um número inteiro entre -9223372036854775808 e 9223372036854775807, sem casas decimais ou notação científica.",
        JsonValueKind.Array when valor.EnumerateArray().Any(static elemento => elemento.ValueKind != JsonValueKind.String) => "Informe somente textos na lista de valores da condição.",
        _ => null,
    };
}
