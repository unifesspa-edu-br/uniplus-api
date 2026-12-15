namespace Unifesspa.UniPlus.Regras.Entradas;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Lê a forma das condições do item, preservando alternativas e posições.</summary>
public static class LeituraDasCondicoesDoItem
{
    public static readonly DomainError AlternativasVazias = new(
        "ClausulaDnf.ClausulaVazia", "Neste campo, a condição precisa de ao menos uma alternativa; omita-a para valer sempre.");

    public static FieldError RecusaDasAlternativasVazias(string campo) => new(campo, AlternativasVazias);

    public static (PredicadoDnf? Valor, IReadOnlyList<FieldError> Recusas) Ler(IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? alternativas, string campo)
    {
        if (alternativas is null) return (null, []);
        if (alternativas.Count == 0) return (null, [RecusaDasAlternativasVazias(campo)]);
        (PredicadoDnf? valor, IReadOnlyList<FieldError> recusas) = LerEntrada(ParaEntradaDaLeitura(alternativas), campo);
        return (valor, [.. recusas.Select(NomeDoCampo)]);
    }

    public static (PredicadoDnf? Valor, IReadOnlyList<FieldError> Recusas) LerEntrada(
        IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput?>?>? alternativas, string campo)
    {
        if (alternativas is null) return (null, []);
        List<(int Clausula, CondicaoDnf Condicao)> linhas = [];
        List<FieldError> recusas = [];
        for (int indice = 0; indice < alternativas.Count; indice++)
            LerAlternativa(alternativas[indice], indice, campo, linhas, recusas);
        if (recusas.Count > 0) return (null, recusas);
        return (PredicadoDnf.CriarDeCondicoesAgrupadas(linhas).Value!, []);
    }

    public static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> ParaEntrada(
        IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? alternativas)
    {
        JsonElement semValor = JsonSerializer.SerializeToElement<string?>(null);
        return [.. (alternativas ?? []).Select(alternativa => (IReadOnlyList<CondicaoPrecondicaoInput>)
            [.. alternativa.Select(condicao => new CondicaoPrecondicaoInput(condicao.CodigoDoDado ?? string.Empty, condicao.Operador, condicao.Valor ?? semValor))])];
    }

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput?>?> ParaEntradaDaLeitura(
        IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>> alternativas) =>
        [.. alternativas.Select(alternativa => alternativa is null ? null : (IReadOnlyList<CondicaoPrecondicaoInput?>)
            [.. alternativa.Select(condicao => ParaEntrada(condicao))])];

    private static CondicaoPrecondicaoInput? ParaEntrada(CondicaoSobreDadoNoDocumento? condicao) =>
        condicao is null ? null : new(condicao.CodigoDoDado!, condicao.Operador, condicao.Valor ?? default);

    private static void LerAlternativa(IReadOnlyList<CondicaoPrecondicaoInput?>? alternativa, int indice, string campo,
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

    private static void LerLinha(CondicaoPrecondicaoInput? citada, int indice, string caminho,
        List<(int Clausula, CondicaoDnf Condicao)> linhas, List<FieldError> recusas)
    {
        (CondicaoDnf? condicao, FieldError[] erros) = LerComparacaoDaEntrada(citada, caminho);
        string campoDoValor = $"{caminho}.valor";
        recusas.AddRange(erros.Select(erro => MensagemDoValor(erro, campoDoValor)));
        if (!erros.Any(erro => erro.Field == campoDoValor) && citada is not null && RecusaDoValor(citada) is { } recusa)
            recusas.Add(new FieldError(campoDoValor, recusa));
        else if (condicao is not null) linhas.Add((indice, condicao));
    }

    public static (CondicaoDnf? Condicao, FieldError[] Recusas) LerComparacao(CondicaoSobreDadoNoDocumento? citada, string campo)
    {
        (CondicaoDnf? condicao, FieldError[] recusas) = LerComparacaoDaEntrada(ParaEntrada(citada), campo);
        return (condicao, [.. recusas.Select(NomeDoCampo)]);
    }

    private static (CondicaoDnf? Condicao, FieldError[] Recusas) LerComparacaoDaEntrada(CondicaoPrecondicaoInput? citada, string campo)
    {
        if (citada is null) return (null, [new FieldError(campo, new DomainError("CondicaoDnf.DadoObrigatorio", "A condição não pode ser vazia."))]);
        Result<CondicaoDnf> lida = CondicaoDnf.CriarInformada(citada.Dado, citada.Operador, citada.Valor);
        IEnumerable<FieldError> erros = citada.Valor.ValueKind == JsonValueKind.Undefined
            ? [.. lida.Errors.Where(static recusa => recusa.Field != CondicaoDnf.CampoValor), new(CondicaoDnf.CampoValor, new DomainError("CondicaoDnf.FormaIncoerenteComOperador", "O valor da condição é obrigatório."))]
            : lida.Errors;
        return (lida.Value, [.. erros.Select(recusa => recusa.NoCaminhoDe(campo))]);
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

    private static DomainError? RecusaDoValor(CondicaoPrecondicaoInput citada)
    {
        JsonElement valor = citada.Valor;
        if (valor.ValueKind == JsonValueKind.Undefined) return null;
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
