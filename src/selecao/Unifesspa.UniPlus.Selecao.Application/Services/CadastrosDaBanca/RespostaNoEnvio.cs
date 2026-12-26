namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A resposta a um dado como foi gravada no envio, e o texto dele na versão da chamada.</summary>
internal static class RespostaNoEnvio
{
    internal static OcorrenciaDeGrupoInscricao? Pessoa(string grupo, string ocorrencia, PreenchimentoDoCandidato lido) =>
        lido.Grupos.TryGetValue(grupo, out IReadOnlyList<OcorrenciaDeGrupoInscricao>? pessoas)
            ? pessoas.FirstOrDefault(pessoa => string.Equals(pessoa.Id, ocorrencia, StringComparison.Ordinal))
            : null;

    internal static JsonElement? DaPessoaCandidata(string dado, FormularioDaInscricao lido) =>
        lido.Preenchimento.Respostas.TryGetValue(dado, out JsonElement resposta) || lido.Derivados.TryGetValue(dado, out resposta) ? resposta : null;

    internal static JsonElement? DoFamiliar(string dado, OcorrenciaDeGrupoInscricao? pessoa)
    {
        if (pessoa is null) return null;
        return pessoa.Respostas.TryGetValue(dado, out JsonElement resposta) ? resposta : pessoa.Calculadas.GetValueOrDefault(dado)?.Resposta;
    }

    /// <param name="dado">O dado.</param>
    /// <param name="deFamiliar">Se é o dado perguntado a cada pessoa de um grupo.</param>
    /// <param name="grupo">O grupo da pessoa; nulo para procurar em todos.</param>
    /// <param name="versao">Os dados da versão que a chamada segue.</param>
    internal static DadoDoProcesso? NaVersao(string dado, bool deFamiliar, string? grupo, DadosDaVersao versao) =>
        (deFamiliar ? DoGrupo(dado, grupo, versao) : versao.Coletados.GetValueOrDefault(dado)) ?? versao.Derivados.GetValueOrDefault(dado);

    private static DadoDoProcesso? DoGrupo(string dado, string? grupo, DadosDaVersao versao) =>
        versao.Grupos.Where(candidato => grupo is null || string.Equals(candidato.Codigo, grupo, StringComparison.Ordinal))
            .Select(candidato => candidato.Subitens.GetValueOrDefault(dado)).FirstOrDefault(static campo => campo is not null);
}
