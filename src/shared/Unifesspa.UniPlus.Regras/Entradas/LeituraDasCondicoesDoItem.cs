namespace Unifesspa.UniPlus.Regras.Entradas;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Lê a forma das condições do item, preservando alternativas e posições.</summary>
public static class LeituraDasCondicoesDoItem
{
    public static (PredicadoDnf? Valor, IReadOnlyList<FieldError> Recusas) Ler(IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? alternativas, string campo)
    {
        if (alternativas is null) return (null, []);
        List<(int Clausula, CondicaoDnf Condicao)> linhas = [];
        List<FieldError> recusas = [];
        for (int indice = 0; indice < alternativas.Count; indice++)
            LerAlternativa(alternativas[indice], indice, campo, linhas, recusas);
        if (recusas.Count > 0) return (null, recusas);
        PredicadoDnf predicado = alternativas.Count == 0
            ? PredicadoDnf.CriarDeCondicoesAgrupadas(linhas).Value!
            : EntradaDeRegras.LerPredicado(ParaEntrada(alternativas)).Completo!;
        return (predicado, []);
    }

    public static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> ParaEntrada(
        IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? alternativas)
    {
        JsonElement semValor = JsonSerializer.SerializeToElement<string?>(null);
        return [.. (alternativas ?? []).Select(alternativa => (IReadOnlyList<CondicaoPrecondicaoInput>)
            [.. alternativa.Select(condicao => new CondicaoPrecondicaoInput(condicao.CodigoDoDado ?? string.Empty, condicao.Operador, condicao.Valor ?? semValor))])];
    }

    private static void LerAlternativa(IReadOnlyList<CondicaoSobreDadoNoDocumento> alternativa, int indice, string campo,
        List<(int Clausula, CondicaoDnf Condicao)> linhas, List<FieldError> recusas)
    {
        string caminho = $"{campo}[{indice}]";
        if (alternativa is null)
        {
            recusas.Add(new FieldError(caminho, new DomainError("ClausulaDnf.ClausulaVazia", "Uma alternativa deve ter ao menos uma condição.")));
            return;
        }
        if (alternativa.Count == 0)
            recusas.Add(new FieldError(caminho, new DomainError("ClausulaDnf.ClausulaVazia", "Uma alternativa deve ter ao menos uma condição.")));
        for (int posicao = 0; posicao < alternativa.Count; posicao++)
            LerLinha(alternativa[posicao], indice, $"{caminho}[{posicao}]", linhas, recusas);
    }

    private static void LerLinha(CondicaoSobreDadoNoDocumento? citada, int indice, string caminho,
        List<(int Clausula, CondicaoDnf Condicao)> linhas, List<FieldError> recusas)
    {
        (CondicaoDnf? condicao, FieldError[] erros) = LerComparacao(citada, caminho);
        string campoDoValor = $"{caminho}.valor";
        recusas.AddRange(erros.Select(erro => MensagemDoValor(erro, campoDoValor)));
        if (!erros.Any(erro => erro.Field == campoDoValor) && citada is not null && RecusaDoValor(citada) is { } recusa)
            recusas.Add(new FieldError(campoDoValor, recusa));
        else if (condicao is not null) linhas.Add((indice, condicao));
    }

    public static (CondicaoDnf? Condicao, FieldError[] Recusas) LerComparacao(CondicaoSobreDadoNoDocumento? citada, string campo)
    {
        if (citada is null) return (null, [new FieldError(campo, new DomainError("CondicaoDnf.DadoObrigatorio", "A condição não pode ser vazia."))]);
        JsonElement semValor = JsonSerializer.SerializeToElement<string?>(null);
        Result<CondicaoDnf> lida = CondicaoDnf.CriarInformada(citada.CodigoDoDado, citada.Operador, citada.Valor ?? semValor);
        IEnumerable<FieldError> erros = citada.Valor is null
            ? [.. lida.Errors.Where(static recusa => recusa.Field != CondicaoDnf.CampoValor), new(CondicaoDnf.CampoValor, new DomainError("CondicaoDnf.FormaIncoerenteComOperador", "O valor da condição é obrigatório."))]
            : lida.Errors;
        return (lida.Value, [.. erros.Select(recusa => NomeDoCampo(recusa).NoCaminhoDe(campo))]);
    }

    private static FieldError NomeDoCampo(FieldError recusa) => recusa with { Field = NomeDoCampo(recusa.Field) };

    public static string? NomeDoCampo(string? campo) => campo switch
    {
        CondicaoDnf.CampoDado => "codigoDoDado",
        not null when campo.EndsWith(".dado", StringComparison.Ordinal) => string.Concat(campo.AsSpan(0, campo.Length - 5), ".codigoDoDado"),
        _ => campo,
    };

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
