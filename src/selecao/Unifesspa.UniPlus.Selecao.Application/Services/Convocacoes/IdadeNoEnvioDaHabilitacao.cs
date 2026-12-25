namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// A idade em anos completos no dia do primeiro envio aceito da habilitação, em cada convocação. O dia não muda com a correção nem com o
/// novo envio, e a idade não é gravada: sai da data de nascimento da inscrição.
/// </summary>
internal static class IdadeNoEnvioDaHabilitacao
{
    internal const string Dado = "IDADE_NO_ENVIO_DA_HABILITACAO";

    /// <param name="obrigatorios">Os códigos dos formulários obrigatórios da fase da chamada; o facultativo não conta.</param>
    /// <param name="daConvocacao">Os formulários de uma convocação só, com o instante do primeiro envio de cada um; nulo no rascunho.</param>
    /// <returns>O menor instante entre os obrigatórios enviados; nulo quando nenhum foi enviado.</returns>
    internal static DateTimeOffset? PrimeiroEnvio(
        IReadOnlySet<string> obrigatorios, IEnumerable<(string FormularioCodigo, DateTimeOffset? EnviadoEm)> daConvocacao) =>
        daConvocacao.Where(formulario => obrigatorios.Contains(formulario.FormularioCodigo)).Min(static formulario => formulario.EnviadoEm);

    /// <param name="respostas">As respostas da inscrição, onde se pergunta a data de nascimento.</param>
    /// <param name="noDiaDe">O instante de cujo dia se conta a idade; nulo quando não há envio.</param>
    /// <returns>A idade, ou indeterminado sem o dia ou sem data de nascimento válida.</returns>
    internal static DadoResolvido Calcular(IReadOnlyDictionary<string, JsonElement> respostas, EnvioDasRespostas? noDiaDe) =>
        noDiaDe is not null && respostas.TryGetValue(DadosCitadosNaVersaoFixada.NascimentoDoCandidato, out JsonElement resposta)
        && DiaDoCalendario.Ler(resposta) is { } nascimento
            ? DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(DerivadosDoSistemaInscricao.IdadeEmAnos(nascimento, noDiaDe.Dia)))
            : DadoResolvido.Indeterminado();
}
