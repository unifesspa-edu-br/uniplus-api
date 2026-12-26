namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Um arquivo que a pessoa enviou no recurso, com a situação dele agora.</summary>
public sealed record DocumentoDoRecursoDto(
    Guid ArquivoId,
    [property: Description("O documento do formulário do recurso a que o arquivo responde.")] Guid ExigenciaId,
    [property: Description("O nome do documento.")] string Nome,
    [property: Description("Como a tela chama o arquivo, entre os do mesmo documento: Arquivo 1, Arquivo 2.")] string Rotulo,
    [property: Description("O tipo de mídia do arquivo, como application/pdf.")] string TipoDeMidia,
    [property: Description("O tamanho em bytes; nulo enquanto o arquivo não está verificado.")] long? TamanhoBytes,
    [property: Description("Quando o envio do arquivo foi confirmado.")] DateTimeOffset ConfirmadoEm,
    CodigoComRotulo<SituacaoDoArquivoDoCandidato> Situacao,
    [property: Description("O que dizer à pessoa, com o motivo da recusa; nula quando o arquivo passou na verificação.")] string? Mensagem,
    [property: Description("Se o arquivo consta da última versão enviada. O que não consta só entra quando a pessoa apresenta ou altera o recurso.")] bool NaVersaoAtual,
    [property: Description("Se a pessoa retirou o arquivo: ele continua na última versão enviada e sai da próxima.")] bool Retirado,
    bool PodeAbrir,
    bool PodeRetirar);

/// <summary>Um arquivo que consta de uma versão do recurso, com a situação dele agora.</summary>
public sealed record DocumentoDoComprovanteDoRecursoDto(
    Guid ArquivoId,
    [property: Description("O documento do formulário do recurso a que o arquivo responde.")] Guid ExigenciaId,
    [property: Description("O nome do documento.")] string Nome,
    [property: Description("Como a tela chama o arquivo, entre os do mesmo documento: Arquivo 1, Arquivo 2.")] string Rotulo,
    [property: Description("O SHA-256 do arquivo; nulo quando a versão foi enviada antes do resultado da verificação.")] string? HashSha256,
    CodigoComRotulo<SituacaoDoArquivoDoCandidato> Situacao,
    [property: Description("O que dizer à pessoa, com o motivo da recusa; nula quando o arquivo passou na verificação.")] string? Mensagem,
    bool PodeAbrir);
