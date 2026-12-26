namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um documento e uma das respostas que o dispensaram, como ela foi lida no envio.</summary>
/// <param name="DeQuem">A pessoa do grupo que respondeu; nula quando é a pessoa candidata, fora do grupo.</param>
/// <param name="Posicao">
/// A posição dessa pessoa na ordem em que foi informada. A da pessoa candidata é negativa, para ela vir antes da família: primeiro o que
/// respondeu fora do grupo, depois o que respondeu como membro dele.
/// </param>
/// <param name="Dado">O dado respondido.</param>
/// <param name="Resposta">O que foi respondido.</param>
/// <param name="Documento">O documento dispensado.</param>
/// <param name="GrupoInteiro">O grupo cujas pessoas todas a resposta dispensa; nulo nos demais casos.</param>
internal sealed record DispensaLida(
    PessoaDoItemDto? DeQuem, int Posicao, string Dado, JsonElement? Resposta, DocumentoDispensadoDto Documento, string? GrupoInteiro)
{
    private const int ForaDoGrupo = -2;
    private const int CandidataNoGrupo = -1;

    // A impressão padrão do registro levaria a resposta aos logs.
    public override string ToString() => nameof(DispensaLida);

    /// <returns>Nulo para a banca que não as recebe e quando não se sabe se a pessoa passa pela etapa.</returns>
    internal static IReadOnlyList<DispensaLida>? De(DocumentosApurados apurado, FormularioDaInscricao lido) =>
        apurado.Etapa.Dispensados is { } dispensados
            ? [.. dispensados.SelectMany(dispensado => dispensado.Respostas.Select(resposta => Ler(dispensado, resposta, apurado, lido)))]
            : null;

    private static DispensaLida Ler(
        DocumentoDispensado dispensado, RespostaQueDispensa resposta, DocumentosApurados apurado, FormularioDaInscricao lido)
    {
        PessoaDoItemDto? doDocumento = dispensado is { GrupoCodigo: { } grupo, OcorrenciaId: { } ocorrencia }
            ? apurado.PessoaDoGrupo((grupo, ocorrencia)) with { Cpf = null }
            : null;
        DocumentoDispensadoDto documento = new(
            new(dispensado.Exigencia.Id, dispensado.Exigencia.TipoDocumentoNome), dispensado.Respostas.Count > 1);
        string? grupoInteiro = dispensado.OcorrenciaId is null ? dispensado.GrupoCodigo : null;
        return resposta.DaPessoaCandidata || doDocumento is null
            ? new(null, ForaDoGrupo, resposta.Dado, RespostaNoEnvio.DaPessoaCandidata(resposta.Dado, lido),
                documento with { Pessoa = doDocumento }, grupoInteiro)
            : DoFamiliar(resposta.Dado, doDocumento, documento, lido.Preenchimento);
    }

    private static DispensaLida DoFamiliar(
        string dado, PessoaDoItemDto pessoa, DocumentoDispensadoDto documento, PreenchimentoDoCandidato lido)
    {
        List<OcorrenciaDeGrupoInscricao> pessoas = [.. lido.Grupos[pessoa.GrupoCodigo]];
        int posicao = pessoas.FindIndex(outra => string.Equals(outra.Id, pessoa.OcorrenciaId, StringComparison.Ordinal));
        return new(pessoa, CandidatoComoMembro.EhDoCandidato(pessoas[posicao].Respostas) ? CandidataNoGrupo : posicao, dado,
            RespostaNoEnvio.DoFamiliar(dado, pessoas[posicao]), documento, GrupoInteiro: null);
    }
}
