namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os dados de uma pessoa que a etapa analisa, com o valor que a avaliação das condições usou. Deles, o cadastro mostra como calculados os
/// que o sistema calcula; a modalidade da convocação fica fora, porque já está no próprio cadastro.
/// </summary>
/// <param name="Pessoa">O grupo e a ocorrência da pessoa da família; nulo quando os dados são da pessoa candidata.</param>
/// <param name="Valores">O valor de cada dado analisado, pelo código.</param>
internal sealed record CalculadosDaPessoa((string Grupo, string OcorrenciaId)? Pessoa, IReadOnlyDictionary<string, JsonElement> Valores)
{
    /// <param name="avaliado">O formulário com que as condições foram avaliadas.</param>
    /// <param name="analisados">Os dados que a etapa analisa nessa avaliação.</param>
    /// <param name="gravados">Os dados calculados da pessoa candidata que o envio gravou, com o nome de cada município.</param>
    /// <returns>A pessoa candidata e depois as da família, na ordem em que foram informadas; só as que têm algum desses dados.</returns>
    internal static IReadOnlyList<CalculadosDaPessoa> Analisados(
        AvaliacaoFormulario avaliado, DadosAnalisados analisados, IReadOnlyDictionary<string, JsonElement> gravados) =>
    [
        .. DasPessoasDaFamilia(avaliado, analisados)
            .Prepend(new(null, ComONomeDoMunicipio(Escolher(avaliado.Dados, analisados.DoCandidato), gravados)))
            .Where(static daPessoa => daPessoa.Valores.Count > 0),
    ];

    private static IEnumerable<CalculadosDaPessoa> DasPessoasDaFamilia(AvaliacaoFormulario avaliado, DadosAnalisados analisados) =>
        from grupo in avaliado.Grupos
        from ocorrencia in grupo.Ocorrencias
        let pessoa = (grupo.Codigo, ocorrencia.Id)
        where analisados.PorOcorrencia.ContainsKey(pessoa)
        select new CalculadosDaPessoa(pessoa, Escolher(ocorrencia.Dados, analisados.PorOcorrencia[pessoa]));

    private static Dictionary<string, JsonElement> Escolher(IReadOnlyDictionary<string, DadoResolvido> dados, IReadOnlySet<string> analisados) =>
        analisados.Where(static codigo => !string.Equals(codigo, ModalidadeDoCandidato.DadoDaConvocacao, StringComparison.Ordinal))
            .ToDictionary(static codigo => codigo, codigo => dados[codigo].Valor!.Value, StringComparer.Ordinal);

    // A avaliação das condições usa só o código do município.
    private static Dictionary<string, JsonElement> ComONomeDoMunicipio(
        Dictionary<string, JsonElement> avaliados, IReadOnlyDictionary<string, JsonElement> gravados) =>
        avaliados.ToDictionary(static avaliado => avaliado.Key,
            avaliado => gravados.TryGetValue(avaliado.Key, out JsonElement gravado) && TemONomeDoMunicipio(gravado, avaliado.Value) ? gravado : avaliado.Value,
            StringComparer.Ordinal);

    private static bool TemONomeDoMunicipio(JsonElement gravado, JsonElement avaliado) =>
        ValorDeMunicipio.TentarLer(gravado, out string codigo, out string? nome) && nome is not null
        && string.Equals(codigo, ValorDeMunicipio.Codigo(avaliado), StringComparison.Ordinal);
}
