namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O código SHA-256 que identifica as entradas de um cálculo: a versão publicada, a versão do cálculo e, de cada pessoa, os dados que ele
/// usa. O mesmo resumo dispensa um cálculo novo, e um resumo diferente mostra que o último está defasado.
/// </summary>
/// <remarks>
/// <para>
/// Entram os valores, e não a identidade dos registros: importar de novo a mesma nota não muda o resumo. A revisão da inscrição não entra,
/// porque muda sem que mude o que o cálculo usa, como ao gravar a faixa etária calculada.
/// </para>
/// <para>
/// É formado de dado pessoal, sem segredo: não pode sair em consulta, mensagem nem registro técnico. Os nomes dos campos fazem parte do
/// conteúdo: trocá-los faria todos os cálculos já gravados parecerem defasados.
/// </para>
/// </remarks>
public static class ResumoDasEntradas
{
    // As casas gravadas: 3 na nota da área; na soma ponderada, mais as 2 do peso.
    private const int CasasDaNota = 3;
    private const int CasasDaSoma = 5;

    /// <param name="pessoas">Todas as que participam do cálculo; a ordem em que vêm não muda o resumo.</param>
    public static string De(Guid versaoConfiguracaoId, IReadOnlyCollection<PessoaNoCalculo> pessoas) => Resumir(new JsonObject
    {
        ["versaoDaConfiguracao"] = versaoConfiguracaoId,
        ["versaoDoCalculo"] = VersaoDoCalculoDaClassificacao.Atual,
        // Um resumo por pessoa, e não um documento só com todas: são dezenas de milhares.
        ["pessoas"] = new JsonArray([.. pessoas.OrderBy(static pessoa => pessoa.Dados.InscricaoId.ToString(), StringComparer.Ordinal).Select(static pessoa => JsonValue.Create(Resumir(Pessoa(pessoa))))]),
    });

    private static string Resumir(JsonObject conteudo) => HashCanonicalComputer.ComputeSha256Hex(HashCanonicalComputer.ComputeSnapshotBytes(conteudo));

    private static JsonObject Pessoa(PessoaNoCalculo pessoa) => new()
    {
        ["inscricao"] = pessoa.Dados.InscricaoId,
        ["numero"] = pessoa.Dados.NumeroInscricao,
        ["primeiraOpcao"] = pessoa.Dados.Opcoes.Primeira,
        ["segundaOpcao"] = pessoa.Dados.Opcoes.Segunda,
        ["listaDeEspera"] = pessoa.Dados.Opcoes.ListaDeEspera,
        ["nascimento"] = pessoa.Dados.DataDeNascimento?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
        ["edicoes"] = Codigos(pessoa.Dados.Edicoes.Select(static edicao => edicao.Codigo)),
        ["dados"] = new JsonObject(pessoa.Dados.Dados.Select(static dado => KeyValuePair.Create(dado.Key, (JsonNode?)Dado(dado.Value)))),
        ["cursos"] = new JsonArray([.. pessoa.Dados.OfertasEscolhidas().Select(oferta => Curso(pessoa, oferta))]),
    };

    private static JsonObject Dado(DadoResolvido dado) => new()
    {
        ["estado"] = dado.Estado.ToString(),
        ["valor"] = dado.Valor is { } valor ? JsonNode.Parse(valor.GetRawText()) : null,
    };

    private static JsonObject Curso(PessoaNoCalculo pessoa, Guid oferta) => new()
    {
        ["oferta"] = oferta,
        ["modalidades"] = Codigos(pessoa.Dados.ModalidadesPorOferta.TryGetValue(oferta, out IReadOnlySet<string>? modalidades) ? modalidades : []),
        ["notas"] = new JsonArray([.. pessoa.EdicoesPorOferta[oferta].OrderBy(static edicao => edicao.Edicao.Codigo, StringComparer.Ordinal).Select(Edicao)]),
    };

    private static JsonObject Edicao(EdicaoDoEnemNaOferta edicao) => new()
    {
        ["edicao"] = edicao.Edicao.Codigo,
        ["retorno"] = edicao.Retorno.Forma.ToString(),
        ["somaPonderada"] = Decimal(edicao.Media?.SomaPonderada, CasasDaSoma),
        ["somaDosPesos"] = Decimal(edicao.Media?.SomaDosPesos, CasasDaSoma),
        ["areas"] = new JsonArray([.. edicao.Areas.OrderBy(static area => area.AreaCodigo, StringComparer.Ordinal).Select(Area)]),
    };

    private static JsonObject Area(AreaDaAvaliacao area) => new()
    {
        ["area"] = area.AreaCodigo,
        ["nota"] = Decimal(area.Nota, CasasDaNota),
        ["situacao"] = area.Situacao.ToString(),
    };

    private static JsonArray Codigos(IEnumerable<string> codigos) => [.. codigos.Order(StringComparer.Ordinal).Select(static codigo => JsonValue.Create(codigo))];

    // Sempre com as mesmas casas: 800 e 800,000 são a mesma nota.
    private static string? Decimal(decimal? valor, int casas) => valor is { } existe ? HashCanonicalComputer.SerializeDecimalCanonical(existe, casas) : null;
}
