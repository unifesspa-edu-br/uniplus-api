namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Dos documentos que não são pedidos, os que uma resposta do formulário dispensou, com as respostas que decidiram isso. O que não é pedido
/// só por outro motivo, como a modalidade ou um dado calculado, fica fora.
/// </summary>
/// <param name="formulario">O formulário avaliado, com os dados da pessoa candidata e os de cada pessoa dos grupos.</param>
/// <param name="membros">As pessoas dos grupos que aparecem, pelo grupo e pela ocorrência.</param>
/// <param name="perguntados">Os dados que o formulário pergunta.</param>
internal sealed class DocumentosDispensadosPorResposta(
    AvaliacaoFormulario formulario, IReadOnlyDictionary<(string Grupo, string Ocorrencia), OcorrenciaDoGrupo> membros, IReadOnlySet<string> perguntados)
{
    /// <returns>Na ordem dos documentos avaliados.</returns>
    internal IReadOnlyList<DocumentoDispensado> Entre(IEnumerable<DocumentoAvaliado> documentos) =>
    [
        .. documentos
            // O grupo que não aparece ou não tem pessoas é avaliado uma vez, sem pessoa: não há de quem seja o documento.
            .Where(static documento => documento.Situacao == SituacaoDoDocumento.NaoExigido
                && (documento.GrupoCodigo is null || documento.OcorrenciaId is not null))
            .Select(Apurar)
            .Where(static dispensado => dispensado.Respostas.Count > 0)
            .DistinctBy(static dispensado => (dispensado.Exigencia.Id, dispensado.OcorrenciaId)),
    ];

    private DocumentoDispensado Apurar(DocumentoAvaliado documento)
    {
        DocumentoExigido exigencia = documento.Documento;
        if (documento is not { GrupoCodigo: { } grupo, OcorrenciaId: { } ocorrencia })
            return new(exigencia, null, null, DaPessoaCandidata(exigencia));

        // Sem os dados da pessoa, a exigência só é falsa quando a resposta da candidata basta para todo o grupo.
        if (exigencia.AplicavelPara(formulario.Dados) == Ternario.Falso)
            return new(exigencia, grupo, null, DaPessoaCandidata(exigencia));

        OcorrenciaDoGrupo membro = membros[(grupo, ocorrencia)];
        return new(exigencia, grupo, ocorrencia, [.. exigencia.RespostasQueDispensam(membro.ComOsDadosDaPessoa(formulario.Dados), perguntados)
            .Select(dado => new RespostaQueDispensa(dado, DaPessoaCandidata: !membro.Atributos.ContainsKey(dado)))]);
    }

    private RespostaQueDispensa[] DaPessoaCandidata(DocumentoExigido exigencia) =>
        [.. exigencia.RespostasQueDispensam(formulario.Dados, perguntados).Select(static dado => new RespostaQueDispensa(dado, DaPessoaCandidata: true))];
}
