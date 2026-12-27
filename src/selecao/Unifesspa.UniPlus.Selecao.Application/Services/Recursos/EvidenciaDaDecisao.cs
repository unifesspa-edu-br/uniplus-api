namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que os comprovantes que a votação conferiu registraram de cada documento. O comprovante identifica cada arquivo só pelo SHA-256
/// do conteúdo.
/// </summary>
/// <param name="Comprovantes">Os comprovantes que a votação conferiu.</param>
internal sealed record EvidenciaDaDecisao(IReadOnlyList<DocumentosDoComprovanteEmitido> Comprovantes)
{
    /// <summary>
    /// Os SHA-256 do documento entre os comprovantes informados: os do mais recente de convocação que o lista, se tiver arquivo; se
    /// não, os do mais recente da inscrição que o lista, com ou sem arquivo. Nunca se volta a um envio de convocação anterior. O
    /// formulário que serve à inscrição e à chamada lista, sem arquivo, o documento entregue só na inscrição.
    /// </summary>
    internal string[] DoMaisRecente(IReadOnlyCollection<Guid> comprovanteIds, Guid exigenciaId, string? ocorrenciaId)
    {
        DocumentosDoComprovanteEmitido[] informados = [.. Comprovantes.Where(comprovante => comprovanteIds.Contains(comprovante.Id))
            .OrderByDescending(static comprovante => comprovante.Instante).ThenByDescending(static comprovante => comprovante.Id)];
        string[] daConvocacao = Registrados(
            informados.Where(static comprovante => comprovante.ConvocacaoId is not null), exigenciaId, ocorrenciaId);

        return daConvocacao.Length > 0
            ? daConvocacao
            : Registrados(informados.Where(static comprovante => comprovante.ConvocacaoId is null), exigenciaId, ocorrenciaId);
    }

    private static string[] Registrados(
        IEnumerable<DocumentosDoComprovanteEmitido> comprovantes, Guid exigenciaId, string? ocorrenciaId) =>
        comprovantes
            .Select(comprovante => comprovante.Documentos
                .FirstOrDefault(documento => documento.ExigenciaId == exigenciaId && documento.OcorrenciaId == ocorrenciaId))
            .FirstOrDefault(static documento => documento is not null) is { } registrado
                ? [.. registrado.Arquivos.Select(static arquivo => arquivo.HashSha256)]
                : [];
}
