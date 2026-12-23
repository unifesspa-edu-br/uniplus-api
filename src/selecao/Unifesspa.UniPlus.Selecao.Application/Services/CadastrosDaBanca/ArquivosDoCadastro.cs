namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using System.Collections.Frozen;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os arquivos verificados de cada documento de uma inscrição, contando a exigência que usa o arquivo enviado em outra (ADR-0072,
/// UNI-REQ-0665).
/// </summary>
internal sealed class ArquivosDoCadastro
{
    private readonly Dictionary<Guid, Guid> _envioDoDocumento;
    private readonly ILookup<Guid, ArquivoDoCadastro> _arquivos;

    internal ArquivosDoCadastro(DocumentosDosEnvios lidos, Guid inscricaoId, IReadOnlyCollection<DocumentoExigido> exigencias)
    {
        ApresentacaoDeDocumento[] documentos = [.. lidos.Apresentacoes.Where(documento => documento.InscricaoId == inscricaoId)];
        _envioDoDocumento = documentos.ToDictionary(static documento => documento.Id, static documento => documento.PreenchimentoId);
        ArquivosDaInscricao daInscricao = ArquivosDaInscricao.Criar(
            documentos.ToDictionary(static documento => documento.Id, static documento => (IDocumentoDaInscricao)documento),
            [.. lidos.Arquivos.Where(arquivo => _envioDoDocumento.ContainsKey(arquivo.ApresentacaoId!.Value))],
            correcoes: null, FrozenDictionary<Guid, string>.Empty, permissao: null);
        _arquivos = daInscricao.VerificadosComRotulo().ToLookup(static arquivo => arquivo.Arquivo.ApresentacaoId!.Value,
            static arquivo => new ArquivoDoCadastro(arquivo.Arquivo.Id, arquivo.Rotulo, arquivo.Arquivo.Formato,
                arquivo.Arquivo.TamanhoBytes!.Value, arquivo.Arquivo.HashSha256!));
        Apresentacoes = EnvioDasExigencias.ApresentacoesDeCadaExigencia(exigencias, daInscricao.ApresentacoesVerificadas());
    }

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
