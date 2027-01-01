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
        OcorrenciaDeGrupoInscricao? pessoa = documento is { GrupoCodigo: { } grupo, OcorrenciaId: { } ocorrencia }
            ? RespostaNoEnvio.Pessoa(grupo, ocorrencia, lido.Preenchimento) : null;
        return new(documento.GrupoCodigo, [.. declarados.Select(declarado => declarado.Grupos is null
            ? (declarado.Dado, false, RespostaNoEnvio.DaPessoaCandidata(declarado.Dado, lido))
            : (declarado.Dado, true, RespostaNoEnvio.DoFamiliar(declarado.Dado, pessoa)))]);
    }

    /// <summary>Os dados com o texto da versão, na ordem em que ela os pergunta, como quem consulta os recebe.</summary>
    internal IReadOnlyList<DadoAnalisadoDto> ComoAparecem(DadosDaVersao versao, DadosAnalisadosLidos lidos) => lidos.ComoAparecem(
        Dados.Select(comprovado => (Dado: RespostaNoEnvio.NaVersao(comprovado.Dado, comprovado.DeFamiliar, GrupoCodigo, versao), comprovado.Resposta))
            .Where(static comprovado => comprovado.Dado is not null)
            .OrderBy(static comprovado => comprovado.Dado!.Ordem ?? 0).ThenBy(static comprovado => comprovado.Dado!.Codigo, StringComparer.Ordinal)
            .Select(static comprovado => ItensDaInscricao.RespondidoOuNao(comprovado.Dado!, comprovado.Resposta)));
}
