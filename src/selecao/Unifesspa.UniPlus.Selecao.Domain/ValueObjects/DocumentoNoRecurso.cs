namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um arquivo enviado numa versão do recurso, como estava naquele envio. A situação da verificação não faz parte: ela muda depois.</summary>
/// <param name="ArquivoId">O arquivo enviado.</param>
/// <param name="ExigenciaId">O documento do formulário do recurso a que o arquivo responde.</param>
/// <param name="OcorrenciaId">A pessoa da família, ou outra ocorrência do grupo, de que o documento é; nula no documento sem grupo.</param>
/// <param name="NomeDoDocumento">O nome do documento na versão do edital que rege o prazo.</param>
/// <param name="HashSha256">O SHA-256 do arquivo; nulo quando a versão foi gravada antes do resultado da verificação.</param>
public sealed record DocumentoNoRecurso(Guid ArquivoId, Guid ExigenciaId, string? OcorrenciaId, string NomeDoDocumento, string? HashSha256);
