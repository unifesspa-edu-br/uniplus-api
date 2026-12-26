namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Dos documentos que não são pedidos, os que uma resposta do formulário dispensou, com as respostas que decidiram isso. O que não é pedido
/// só por outro motivo, como a modalidade ou um dado calculado, fica fora.
/// </summary>
/// <remarks>
/// O mesmo tipo de documento pode ser exigido de formas diferentes. Só entra na lista quando nenhuma delas é pedida à pessoa, uma vez, com
/// as respostas que afastaram todas. A resposta comum só vale quando basta, sozinha, para dispensar cada uma das formas. Sem isso, contam as
/// formas obrigatórias, quando há: o que elas têm em comum, se bastar, ou todas as respostas delas. Quando há forma obrigatória e nenhuma
/// delas saiu por resposta, o documento não entra.
/// <para>
/// O documento que a pessoa candidata tem fora do grupo e como membro dele é um só: pedido num dos lugares, não entra; sem ser pedido em
/// nenhum, só conta o de fora do grupo. O que a banca abre apenas para conferir diz se o documento foi pedido, sem gerar linha.
/// </para>
/// </remarks>
/// <param name="formulario">O formulário avaliado, com os dados da pessoa candidata e os de cada pessoa dos grupos.</param>
/// <param name="membros">As pessoas dos grupos que aparecem, pelo grupo e pela ocorrência.</param>
/// <param name="perguntados">Os dados que o formulário pergunta.</param>
internal sealed class DocumentosDispensadosPorResposta(
    AvaliacaoFormulario formulario, IReadOnlyDictionary<(string Grupo, string Ocorrencia), OcorrenciaDoGrupo> membros, IReadOnlySet<string> perguntados)
{
    /// <param name="abertos">Os documentos que a banca abre, da etapa dela ou só para conferir.</param>
    /// <param name="daEtapa">As exigências da etapa, as únicas que geram linha.</param>
    /// <returns>Na ordem em que cada documento aparece entre os avaliados.</returns>
    internal IReadOnlyList<DocumentoDispensado> Entre(IEnumerable<DocumentoAvaliado> abertos, IReadOnlySet<Guid> daEtapa)
    {
        // O grupo que não aparece ou não tem pessoas é avaliado uma vez, sem pessoa: não há de quem seja o documento.
        DocumentoAvaliado[] dePessoas = [.. abertos.Where(static documento => documento.GrupoCodigo is null || documento.OcorrenciaId is not null)];
        HashSet<Guid> foraDoGrupo = DocumentosForaDoGrupo(dePessoas);

        return
        [
            .. dePessoas.GroupBy(documento => DeQuemEQual(documento, foraDoGrupo))
                .Where(static formas => formas.All(static forma => forma.Situacao == SituacaoDoDocumento.NaoExigido))
                .Select(formas => Dispensado([.. formas
                    .Where(forma => forma.GrupoCodigo == formas.Key.Grupo && daEtapa.Contains(forma.Documento.Id))
                    .DistinctBy(static forma => forma.Documento.Id)]))
                .OfType<DocumentoDispensado>()
                .DistinctBy(static dispensado => (dispensado.Exigencia.Id, dispensado.OcorrenciaId)),
        ];
    }

    private static HashSet<Guid> DocumentosForaDoGrupo(DocumentoAvaliado[] dePessoas) =>
        [.. dePessoas.Where(static documento => documento.GrupoCodigo is null).Select(static documento => Identidade(documento.Documento))];

    private (string? Grupo, string? Ocorrencia, Guid Documento) DeQuemEQual(DocumentoAvaliado documento, HashSet<Guid> foraDoGrupo)
    {
        Guid identidade = Identidade(documento.Documento);
        bool daCandidataTambemFora = documento is { GrupoCodigo: { } grupo, OcorrenciaId: { } ocorrencia }
            && foraDoGrupo.Contains(identidade) && CandidatoComoMembro.EhDoCandidato(membros[(grupo, ocorrencia)].Atributos);
        return daCandidataTambemFora ? (null, null, identidade) : (documento.GrupoCodigo, documento.OcorrenciaId, identidade);
    }

    // A exigência que usa o arquivo de outra tem finalidade própria: não é outra forma do mesmo documento.
    private static Guid Identidade(DocumentoExigido exigencia) =>
        exigencia.ExigenciaDeEnvioChave is null ? exigencia.TipoDocumentoOrigemId : exigencia.Id;

    private DocumentoDispensado? Dispensado(DocumentoAvaliado[] formas)
    {
        Apurada[] apuradas = [.. formas.Select(Apurar)];
        bool haObrigatoria = apuradas.Any(static forma => forma.Dispensado.Exigencia.Obrigatorio);
        Apurada[] comResposta = [.. apuradas.Where(static forma => forma.Dispensado.Respostas.Count > 0)];
        Apurada[] deReferencia = [.. comResposta.Where(forma => !haObrigatoria || forma.Dispensado.Exigencia.Obrigatorio)];
        if (deReferencia.Length == 0) return null;

        // A linha só é do grupo inteiro quando a resposta da candidata basta para todas as formas.
        string? ocorrencia = apuradas.All(static forma => forma.Dispensado.OcorrenciaId is null) ? null : formas[0].OcorrenciaId;
        return deReferencia[0].Dispensado with { OcorrenciaId = ocorrencia, Respostas = QueExplicam(comResposta, deReferencia) };
    }

    private RespostaQueDispensa[] QueExplicam(Apurada[] comResposta, Apurada[] deReferencia) =>
        ComunsQueBastam(comResposta)
            ?? ComunsQueBastam(deReferencia)
            ?? [.. deReferencia.SelectMany(static forma => forma.Dispensado.Respostas).Distinct()];

    private RespostaQueDispensa[]? ComunsQueBastam(Apurada[] formas)
    {
        RespostaQueDispensa[] comuns = [.. formas.Skip(1).Aggregate<Apurada, IEnumerable<RespostaQueDispensa>>(
            formas[0].Dispensado.Respostas, static (comuns, forma) => comuns.Intersect(forma.Dispensado.Respostas))];
        HashSet<string> dados = [.. comuns.Select(static resposta => resposta.Dado)];
        bool bastam = formas.All(forma => forma.Dispensado.Exigencia.DispensadaSoPor(forma.Dados, perguntados, dados));
        return comuns.Length > 0 && bastam ? comuns : null;
    }

    private Apurada Apurar(DocumentoAvaliado documento)
    {
        DocumentoExigido exigencia = documento.Documento;
        if (documento is not { GrupoCodigo: { } grupo, OcorrenciaId: { } ocorrencia })
            return PelaCandidata(exigencia, null);

        // Sem os dados da pessoa, a exigência só é falsa quando a resposta da candidata basta para todo o grupo.
        if (exigencia.AplicavelPara(formulario.Dados) == Ternario.Falso)
            return PelaCandidata(exigencia, grupo);

        OcorrenciaDoGrupo membro = membros[(grupo, ocorrencia)];
        IReadOnlyDictionary<string, DadoResolvido> dados = membro.ComOsDadosDaPessoa(formulario.Dados);
        return new(new(exigencia, grupo, ocorrencia, [.. exigencia.RespostasQueDispensam(dados, perguntados)
            .Select(dado => new RespostaQueDispensa(dado, DaPessoaCandidata: !membro.Atributos.ContainsKey(dado)))]), dados);
    }

    private Apurada PelaCandidata(DocumentoExigido exigencia, string? grupo) => new(
        new(exigencia, grupo, null,
            [.. exigencia.RespostasQueDispensam(formulario.Dados, perguntados).Select(static dado => new RespostaQueDispensa(dado, DaPessoaCandidata: true))]),
        formulario.Dados);

    // Uma forma do documento, como sairia na lista, com os dados com que a condição dela é avaliada.
    private sealed record Apurada(DocumentoDispensado Dispensado, IReadOnlyDictionary<string, DadoResolvido> Dados);
}
