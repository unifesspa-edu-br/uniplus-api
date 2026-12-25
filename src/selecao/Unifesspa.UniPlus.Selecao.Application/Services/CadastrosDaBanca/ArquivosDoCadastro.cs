namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using System.Collections.Frozen;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os arquivos verificados de cada documento de uma inscrição que constam do comprovante mais recente de algum envio dela
/// (UNI-REQ-0030 e 0165), contando a exigência que usa o arquivo enviado em outra (ADR-0072, UNI-REQ-0665).
/// </summary>
internal sealed class ArquivosDoCadastro
{
    private readonly Dictionary<Guid, Guid> _envioDoDocumento;
    private readonly ILookup<Guid, ArquivoDoCadastro> _arquivos;

    internal ArquivosDoCadastro(DocumentosDosEnvios lidos, Guid inscricaoId, IReadOnlyCollection<DocumentoExigido> exigencias)
    {
        ApresentacaoDeDocumento[] documentos = [.. lidos.Apresentacoes.Where(documento => documento.InscricaoId == inscricaoId)];
        _envioDoDocumento = documentos.ToDictionary(static documento => documento.Id, static documento => documento.PreenchimentoId);
        ArquivoDaApresentacao[] entregues = [.. lidos.Arquivos.Where(arquivo => _envioDoDocumento.ContainsKey(arquivo.ApresentacaoId!.Value))];
        HashSet<ArquivoDaApresentacao> comprovados = Comprovados(documentos, entregues, lidos.ComprovadosDe(inscricaoId));
        // O rótulo conta todos os arquivos, para ser o mesmo que a pessoa candidata vê.
        _arquivos = ComRotulo(Montar(documentos, entregues), comprovados);
        Apresentacoes = EnvioDasExigencias.ApresentacoesDeCadaExigencia(
            exigencias, Montar(documentos, [.. comprovados]).ApresentacoesVerificadas());
    }

    private static HashSet<ArquivoDaApresentacao> Comprovados(
        ApresentacaoDeDocumento[] documentos, ArquivoDaApresentacao[] arquivos, ArquivosDosComprovantes comprovantes)
    {
        Dictionary<Guid, ApresentacaoDeDocumento> porId = documentos.ToDictionary(static documento => documento.Id);
        return [.. arquivos.Where(arquivo => comprovantes.Contem(porId[arquivo.ApresentacaoId!.Value], arquivo))];
    }

    private static ArquivosDaInscricao Montar(ApresentacaoDeDocumento[] documentos, ArquivoDaApresentacao[] arquivos) =>
        ArquivosDaInscricao.Criar(
            documentos.ToDictionary(static documento => documento.Id, static documento => (IDocumentoDaInscricao)documento),
            arquivos, correcoes: null, FrozenDictionary<Guid, string>.Empty, permissao: null);

    private static ILookup<Guid, ArquivoDoCadastro> ComRotulo(ArquivosDaInscricao daInscricao, HashSet<ArquivoDaApresentacao> comprovados) =>
        daInscricao.VerificadosComRotulo().Where(item => comprovados.Contains(item.Arquivo)).ToLookup(
            static item => item.Arquivo.ApresentacaoId!.Value,
            static item => new ArquivoDoCadastro(item.Arquivo.Id, item.Rotulo, item.Arquivo.Formato,
                item.Arquivo.TamanhoBytes!.Value, item.Arquivo.HashSha256!));

    /// <summary>O que foi entregue em cada exigência, pelo <c>DocumentoExigido.Id</c>.</summary>
    internal IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> Apresentacoes { get; }

    /// <summary>Os arquivos do documento e o envio que o trouxe; sem arquivo e sem envio quando ele não foi entregue.</summary>
    internal (IReadOnlyList<ArquivoDoCadastro> Arquivos, Guid? PreenchimentoId) Do(DocumentoAvaliado documento)
    {
        ApresentacaoDocumento? entregue = Apresentacoes.GetValueOrDefault(documento.Documento.Id, [])
            .SingleOrDefault(apresentacao => apresentacao.OcorrenciaId == documento.OcorrenciaId);
        return entregue is null ? ([], null) : ([.. _arquivos[entregue.Id]], _envioDoDocumento[entregue.Id]);
    }
}
