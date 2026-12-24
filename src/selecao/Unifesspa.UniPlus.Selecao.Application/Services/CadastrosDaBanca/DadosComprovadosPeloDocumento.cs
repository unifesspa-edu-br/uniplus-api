namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os dados que a versão da chamada declara que um documento comprova, com a resposta gravada no envio, para a banca comparar com o
/// documento. Não dependem de a exigência se aplicar nem mudam a situação dela.
/// </summary>
/// <param name="GrupoCodigo">O grupo da pessoa a quem o documento se refere; nulo quando ele não se repete por pessoa.</param>
/// <param name="Dados">Cada dado, se é de um familiar e a resposta; nula quando não foi informada.</param>
internal sealed record DadosComprovadosPeloDocumento(
    string? GrupoCodigo, IReadOnlyList<(string Dado, bool DeFamiliar, JsonElement? Resposta)> Dados)
{
    // A impressão padrão do registro levaria as respostas aos logs.
    public override string ToString() => nameof(DadosComprovadosPeloDocumento);

    /// <returns>Nulo quando a exigência não declara dado que caiba à banca.</returns>
    internal static DadosComprovadosPeloDocumento? Do(DocumentoAvaliado documento, DadosQueAEtapaAnalisa daEtapa, FormularioDaInscricao lido)
    {
        if (!daEtapa.DadosComprovados.TryGetValue(documento.Documento.Id, out IReadOnlyList<(string Dado, IReadOnlyList<string>? Grupos)>? declarados) || declarados.Count == 0) return null;
        OcorrenciaDeGrupoInscricao? pessoa = PessoaDo(documento, lido.Preenchimento);
        return new(documento.GrupoCodigo, [.. declarados.Select(declarado => declarado.Grupos is null
            ? (declarado.Dado, false, DaPessoaCandidata(declarado.Dado, lido))
            : (declarado.Dado, true, DoFamiliar(declarado.Dado, pessoa)))]);
    }

    /// <summary>Os dados com o texto da versão, na ordem em que ela os pergunta, como quem consulta os recebe.</summary>
    internal IReadOnlyList<DadoAnalisadoDto> ComoAparecem(DadosDaVersao versao, DadosAnalisadosLidos lidos) => lidos.ComoAparecem(
        Dados.Select(comprovado => (Dado: NaVersao(comprovado.Dado, comprovado.DeFamiliar, versao), comprovado.Resposta))
            .Where(static comprovado => comprovado.Dado is not null)
            .OrderBy(static comprovado => comprovado.Dado!.Ordem).ThenBy(static comprovado => comprovado.Dado!.Codigo, StringComparer.Ordinal)
            .Select(static comprovado => ItensDaInscricao.RespondidoOuNao(comprovado.Dado!, comprovado.Resposta)));

    private static OcorrenciaDeGrupoInscricao? PessoaDo(DocumentoAvaliado documento, PreenchimentoDoCandidato lido) =>
        documento is { GrupoCodigo: { } grupo, OcorrenciaId: { } ocorrencia } && lido.Grupos.TryGetValue(grupo, out IReadOnlyList<OcorrenciaDeGrupoInscricao>? pessoas)
            ? pessoas.FirstOrDefault(pessoa => string.Equals(pessoa.Id, ocorrencia, StringComparison.Ordinal))
            : null;

    private static JsonElement? DaPessoaCandidata(string dado, FormularioDaInscricao lido) =>
        lido.Preenchimento.Respostas.TryGetValue(dado, out JsonElement resposta) || lido.Derivados.TryGetValue(dado, out resposta) ? resposta : null;

    private static JsonElement? DoFamiliar(string dado, OcorrenciaDeGrupoInscricao? pessoa)
    {
        if (pessoa is null) return null;
        return pessoa.Respostas.TryGetValue(dado, out JsonElement resposta) ? resposta : pessoa.Calculadas.GetValueOrDefault(dado)?.Resposta;
    }

    private DadoDoProcesso? NaVersao(string dado, bool deFamiliar, DadosDaVersao versao) =>
        (deFamiliar ? DoGrupo(dado, versao) : versao.Coletados.GetValueOrDefault(dado)) ?? versao.Derivados.GetValueOrDefault(dado);

    private DadoDoProcesso? DoGrupo(string dado, DadosDaVersao versao) =>
        versao.Grupos.Where(grupo => GrupoCodigo is null || string.Equals(grupo.Codigo, GrupoCodigo, StringComparison.Ordinal))
            .Select(grupo => grupo.Subitens.GetValueOrDefault(dado)).FirstOrDefault(static campo => campo is not null);
}
