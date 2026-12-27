namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As respostas de uma versão do recurso, como o comprovante e a banca as mostram: as perguntas que o formulário apresentou,
/// com os textos que o edital deu a elas.
/// </summary>
internal static class RespostasDaVersaoDoRecurso
{
    private static readonly JsonElement SemResposta = JsonSerializer.SerializeToElement<object?>(null);

    /// <summary>A resposta de cada pergunta apresentada; a que ficou sem resposta vem com o nulo do JSON.</summary>
    internal static Dictionary<string, JsonElement> De(ResultadoRecorrivel resultado, VersaoDoRecurso versao) =>
        PerguntasApresentadas(resultado, versao).ToDictionary(static codigo => codigo,
            codigo => versao.Conteudo.Respostas.GetValueOrDefault(codigo, SemResposta), StringComparer.Ordinal);

    internal static DadosDaVersao Dados(ResultadoRecorrivel resultado) =>
        DadosDaVersao.DosFormularios(resultado.Envelope, [resultado.Formulario]);

    // A pergunta que o formulário escondeu por condição nunca foi vista pela pessoa e não aparece como sem resposta.
    private static IEnumerable<string> PerguntasApresentadas(ResultadoRecorrivel resultado, VersaoDoRecurso versao)
    {
        RegrasDoFormularioDoRecurso regras = RegrasDoFormularioDoRecurso.De(resultado).Value
            ?? throw new InvalidOperationException($"O formulário do recurso da versão {resultado.Versao.Id} do edital não pode ser avaliado.");
        EnvioDasRespostas envio = new(versao.ApresentadaEm, TimeZoneInfo.FindSystemTimeZoneById(resultado.Envelope.FusoHorario));

        return regras.Avaliar(versao.Conteudo.Respostas, versao.Conteudo.Grupos, envio).Itens
            .Where(static item => item.Visivel == Ternario.Verdadeiro).Select(static item => item.DadoCodigo);
    }
}
