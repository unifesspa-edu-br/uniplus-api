namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Leva os documentos do recurso à forma do contrato, com a situação que o arquivo tem agora.</summary>
internal static class ProjecaoDosDocumentosDoRecurso
{
    /// <summary>
    /// Os arquivos que a pessoa tem no recurso: os da última versão, mesmo que retirados depois, e os que ela ainda não incluiu. Quem ainda
    /// não apresentou o recurso não tem documento em versão.
    /// </summary>
    internal static IReadOnlyList<DocumentoDoRecursoDto> Atuais(
        IReadOnlyList<DocumentoNoRecurso> daVersaoAtual, ArquivosDoRecurso arquivos, PrazoDeRecurso prazo, DateTimeOffset agora)
    {
        Dictionary<Guid, DocumentoNoRecurso> naVersao = daVersaoAtual.ToDictionary(static documento => documento.ArquivoId);

        return
        [
            .. from arquivo in arquivos.Confirmados()
               let nome = arquivos.DocumentoDe(arquivo)?.NomeDoDocumento ?? naVersao.GetValueOrDefault(arquivo.Id)?.NomeDoDocumento
               where nome is not null
               select Atual(arquivo, nome, naVersao.ContainsKey(arquivo.Id), arquivos, prazo, agora),
        ];
    }

    /// <summary>Os arquivos que constam da versão. O SHA-256 é o que a versão gravou, sem completar o que faltava naquele envio.</summary>
    /// <param name="pessoas">O título de cada pessoa da família, pelo grupo e ocorrência.</param>
    /// <param name="regras">As regras de comprovação da versão da chamada.</param>
    internal static IReadOnlyList<DocumentoDoComprovanteDoRecursoDto> DaVersao(
        VersaoDoRecurso versao, ArquivosDoRecurso arquivos, PrazoDeRecurso prazo,
        IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string> pessoas, RegrasDeComprovacaoDaVersao? regras, DateTimeOffset agora) =>
    [
        .. from documento in versao.Conteudo.Documentos
           let arquivo = arquivos.ObterDaVersao(documento)
           select new DocumentoDoComprovanteDoRecursoDto(
               arquivo.Id, documento.ExigenciaId, documento.NomeDoDocumento, arquivos.RotuloDe(arquivo), documento.HashSha256,
               SituacaoDoArquivoNoRecurso.De(arquivo), SituacaoDoArquivoNoRecurso.Mensagem(arquivo, prazo, agora), PodeAbrir: arquivo.ChaveDefinitiva is not null,
                Titulo(documento, pessoas, regras)),
    ];

    private static string? Titulo(DocumentoNoRecurso documento, IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string> pessoas,
        RegrasDeComprovacaoDaVersao? regras) =>
        documento.OcorrenciaId is { } ocorrencia && regras is not null
            && ExigenciaDaInscricao.Localizar(regras, documento.ExigenciaId)?.GrupoRepetido is { } grupo
                ? pessoas.GetValueOrDefault((grupo, ocorrencia)) : null;

    private static DocumentoDoRecursoDto Atual(
        ArquivoDaApresentacao arquivo, string nome, bool naVersaoAtual, ArquivosDoRecurso arquivos, PrazoDeRecurso prazo, DateTimeOffset agora)
    {
        bool retirado = arquivos.DocumentoDe(arquivo) is null;

        return new DocumentoDoRecursoDto(
            arquivo.Id, arquivos.ExigenciaDe(arquivo), nome, arquivos.RotuloDe(arquivo),
            arquivo.TipoDeMidia, arquivo.TamanhoBytes, arquivo.ConfirmadoEm!.Value,
            SituacaoDoArquivoNoRecurso.De(arquivo), SituacaoDoArquivoNoRecurso.Mensagem(arquivo, prazo, agora), naVersaoAtual, retirado,
            PodeAbrir: arquivo.ChaveDefinitiva is not null,
            PodeRetirar: !retirado && RetiradaDoArquivoDoRecurso.Recusas(arquivo, prazo, agora).Count == 0, arquivos.MembroDe(arquivo));
    }
}
