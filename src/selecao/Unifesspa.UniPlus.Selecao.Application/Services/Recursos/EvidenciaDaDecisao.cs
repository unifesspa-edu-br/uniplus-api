namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que permite reconhecer os arquivos que uma decisão viu: o que os comprovantes registraram e os arquivos que a inscrição ainda
/// guarda. O comprovante identifica cada arquivo só pelo SHA-256 do conteúdo.
/// </summary>
/// <param name="Comprovantes">Os comprovantes que a decisão citou.</param>
/// <param name="Arquivos">Os arquivos da inscrição, inclusive os que já saíram dela e foram preservados.</param>
/// <param name="Exigencias">Todas as exigências da versão que a chamada segue, que dizem onde o arquivo de cada uma é enviado.</param>
internal sealed record EvidenciaDaDecisao(IReadOnlyList<DocumentosDoComprovanteEmitido> Comprovantes,
    IReadOnlyList<ArquivoDaApresentacao> Arquivos, IReadOnlyCollection<DocumentoExigido> Exigencias)
{
    /// <summary>Os SHA-256 que o comprovante registrou no documento; nenhum quando o comprovante não o lista.</summary>
    internal string[] DoEnvio(Guid comprovanteId, Guid exigenciaId, string? ocorrenciaId) =>
        Registrados(Comprovantes.Where(comprovante => comprovante.Id == comprovanteId), exigenciaId, ocorrenciaId);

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

    /// <summary>
    /// Os arquivos do documento que saíram da inscrição e podem ser abertos: os enviados onde o documento recebe o arquivo, pela
    /// mesma pessoa. O rótulo quem os lista é que dá.
    /// </summary>
    internal IEnumerable<ArquivoDoCadastro> Retirados(DocumentoDoCadastro documento)
    {
        Guid recebe = EnvioDasExigencias.QueRecebeOArquivoDe(Exigencias, documento.Exigencia).Id;

        return Arquivos
            .Where(arquivo => arquivo.ExigenciaId == recebe && arquivo.GrupoCodigo == documento.GrupoCodigo
                && arquivo.MembroId == documento.OcorrenciaId
                && arquivo is { ChaveDefinitiva: not null, HashSha256: not null, TamanhoBytes: not null }
                && arquivo.Situacao is SituacaoDoArquivoDoCandidato.Retirado or SituacaoDoArquivoDoCandidato.Substituido)
            .Select(static arquivo => new ArquivoDoCadastro(
                arquivo.Id, string.Empty, arquivo.Formato, arquivo.TamanhoBytes!.Value, arquivo.HashSha256!));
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
