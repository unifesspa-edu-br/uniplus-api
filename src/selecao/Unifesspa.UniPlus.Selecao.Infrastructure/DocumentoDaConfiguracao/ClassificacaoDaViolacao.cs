namespace Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

using System.Globalization;
using System.Text.Json.Nodes;

using Json.Schema;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Dá nome à violação que a avaliação reporta: propriedade não declarada, tipo, valor (enumeração, valor fixo, padrão, limites),
/// campo obrigatório ausente e versão do formato não suportada. A mensagem descreve a regra e o tipo esperado, nunca o valor.
/// </summary>
internal sealed class ClassificacaoDaViolacao(ArquivosDoEsquema arquivos, JsonObject documento)
{
    private static readonly string[] PalavrasDePropriedadeNaoDeclarada = ["additionalProperties", "unevaluatedProperties"];

    private const string CampoNaoPermitido = "o campo não é permitido nas condições do documento";

    private static readonly Dictionary<string, string> RegrasDosValores = new(StringComparer.Ordinal)
    {
        ["const"] = "deve ter o valor fixo do formato",
        ["enum"] = "deve ser um dos valores permitidos",
        ["pattern"] = "deve respeitar o padrão do campo",
        ["format"] = "deve respeitar o formato do campo",
        ["minLength"] = "o tamanho do texto está fora do limite permitido",
        ["minimum"] = "o número está fora do limite permitido",
        ["exclusiveMinimum"] = "o número está fora do limite permitido",
        ["exclusiveMaximum"] = "o número está fora do limite permitido",
        ["minItems"] = "a quantidade de itens está fora do limite permitido",
        ["maxItems"] = "a quantidade de itens está fora do limite permitido",
        ["uniqueItems"] = "os itens da lista não podem se repetir",
    };

    public IEnumerable<CausaClassificada> Classificar(EvaluationResults violacao)
    {
        string ponteiro = violacao.InstanceLocation.ToString();
        return violacao.Errors is { Count: > 0 } palavras
            ? palavras.Keys.SelectMany(palavra => Classificar(violacao, ponteiro, palavra))
            : SemPalavraDeErro(violacao, ponteiro);
    }

    // O esquema falso não nomeia palavra-chave: é a propriedade que o objeto não declara (additionalProperties) ou o campo que
    // um ramo condicional proíbe.
    private static IEnumerable<CausaClassificada> SemPalavraDeErro(EvaluationResults violacao, string ponteiro) =>
        EhPropriedadeNaoDeclarada(violacao)
            ? [new(0, CausasDaForma.CampoDesconhecido(ponteiro))]
            : [new(3, CausasDaForma.ValorInvalido(ponteiro, CampoNaoPermitido))];

    private IEnumerable<CausaClassificada> Classificar(EvaluationResults violacao, string ponteiro, string palavra) => palavra switch
    {
        "type" => [new(1, CausasDaForma.TipoInvalido(ponteiro, TiposDoEsquema.Esperado(arquivos.Localizar(violacao.SchemaLocation))))],
        "required" => Ausentes(violacao, ponteiro),
        "" => SemPalavraDeErro(violacao, ponteiro),
        "maximum" or "multipleOf" or "maxLength" => [new(3, CausasDaForma.ValorInvalidoComMensagem(ponteiro, MensagemDoLimite(violacao, palavra)))],
        "const" when PonteiroNoDocumento.SegmentosDoPonteiro(ponteiro).Count == 1 => [new(2, CausasDaForma.VersaoDoFormatoNaoSuportada(ponteiro))],
        _ => [new(3, CausasDaForma.ValorInvalido(ponteiro, RegrasDosValores.GetValueOrDefault(palavra, "não atende a uma regra do formato")))],
    };

    private string MensagemDoLimite(EvaluationResults violacao, string palavra)
    {
        JsonNode limite = LocalizarLimite(violacao.SchemaLocation, palavra);
        decimal valor = decimal.Parse(limite.ToJsonString(), CultureInfo.InvariantCulture);
        CultureInfo cultura = CultureInfo.GetCultureInfo("pt-BR");
        int casas = PrecisaoDecimal.CasasDe(valor);
        return palavra switch
        {
            "maximum" => $"O número passa do maior valor aceito. Use no máximo {valor.ToString($"N{casas}", cultura)}.",
            "multipleOf" => $"O número tem mais casas decimais do que o campo aceita. Use no máximo {casas} casas decimais.",
            _ => $"O texto passa do tamanho aceito. Use no máximo {valor.ToString("N0", cultura)} caracteres.",
        };
    }

    private JsonNode LocalizarLimite(Uri localizacao, string palavra)
    {
        string endereco = localizacao.AbsoluteUri;
        while (endereco.Contains('#', StringComparison.Ordinal))
        {
            JsonNode? limite = arquivos.Localizar(new Uri(endereco)).PalavraChave(palavra);
            if (limite is not null) return limite;
            int ultimo = endereco.LastIndexOf('/');
            if (ultimo < endereco.IndexOf('#', StringComparison.Ordinal)) break;
            endereco = endereco[..ultimo];
        }
        throw new InvalidOperationException($"Palavra {palavra} não encontrada no esquema {localizacao}.");
    }

    private static bool EhPropriedadeNaoDeclarada(EvaluationResults violacao) =>
        PalavrasDePropriedadeNaoDeclarada.Any(palavra => violacao.EvaluationPath.ToString().EndsWith($"/{palavra}", StringComparison.Ordinal));

    private IEnumerable<CausaClassificada> Ausentes(EvaluationResults violacao, string ponteiro)
    {
        JsonObject? objeto = PonteiroJson.Resolver(documento, ponteiro) as JsonObject;
        IEnumerable<string> exigidas = arquivos.Localizar(violacao.SchemaLocation).PalavraChave("required") is JsonArray lista
            ? lista.OfType<JsonValue>().Select(static valor => valor.GetValue<string>())
            : [];

        return exigidas.Where(nome => objeto is not null && !objeto.ContainsKey(nome))
            .Select(nome => new CausaClassificada(4, CausasDaForma.CampoObrigatorioAusente(PonteiroJson.Acrescentar(ponteiro, nome))));
    }
}
