namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê o que as inscrições já enviaram: os formulários, os comprovantes e os documentos. O que está em rascunho, a correção que ainda não
/// foi enviada e o que pertence a um recurso não entram. Não autoriza: quem chama já decidiu e registrou o acesso (ADR-0078).
/// </summary>
public interface ILeitorDosEnviosDasInscricoes
{
    /// <summary>Os formulários enviados na inscrição e em cada convocação dela, com os comprovantes, sem nenhuma resposta da pessoa.</summary>
    Task<EnviosDasInscricoes> ListarAsync(IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken);

    /// <summary>
    /// Os documentos que pertencem aos envios informados, com os arquivos de cada um em qualquer situação, e os documentos que os
    /// comprovantes informados listam.
    /// </summary>
    Task<DocumentosDosEnvios> ListarDocumentosAsync(
        IReadOnlyCollection<Guid> preenchimentoIds, IReadOnlyCollection<Guid> comprovanteIds, CancellationToken cancellationToken);
}

/// <summary>Os formulários enviados e os comprovantes de várias inscrições.</summary>
public sealed record EnviosDasInscricoes(IReadOnlyList<FormularioEnviado> Formularios, IReadOnlyList<ComprovanteDoEnvio> Comprovantes)
{
    /// <summary>Os comprovantes do que a inscrição enviou na convocação; vazio quando nela nada foi enviado.</summary>
    internal IEnumerable<ComprovanteDoEnvio> ComprovantesDaConvocacao(Guid inscricaoId, Guid convocacaoId) =>
        Comprovantes.Where(comprovante => comprovante.InscricaoId == inscricaoId && comprovante.ConvocacaoId == convocacaoId);

    /// <summary>O comprovante mais recente de cada envio: o da inscrição e o de cada formulário em cada convocação.</summary>
    internal IEnumerable<ComprovanteDoEnvio> MaisRecentesDeCadaEnvio() => DoMaisRecente(Comprovantes)
        .DistinctBy(static comprovante => (comprovante.InscricaoId, comprovante.ConvocacaoId, comprovante.FormularioCodigo));

    internal static IOrderedEnumerable<ComprovanteDoEnvio> DoMaisRecente(IEnumerable<ComprovanteDoEnvio> comprovantes) =>
        comprovantes.OrderByDescending(static comprovante => comprovante.Instante).ThenByDescending(static comprovante => comprovante.Id);
}

/// <param name="ConvocacaoId">A convocação para a qual o formulário foi enviado; nula quando ele é da inscrição.</param>
/// <param name="EnviadoEm">O instante do primeiro envio; a correção e o novo envio não o mudam.</param>
public sealed record FormularioEnviado(Guid PreenchimentoId, Guid InscricaoId, Guid? ConvocacaoId, string FormularioCodigo, DateTimeOffset EnviadoEm);

/// <param name="ConvocacaoId">A convocação do envio; nula quando o comprovante é o da inscrição.</param>
/// <param name="FormularioCodigo">O formulário enviado para a convocação; nulo no da inscrição, que comprova todos os formulários dela.</param>
/// <param name="Vinculo">O que se sabia do vínculo ativo de graduação da pessoa naquele envio; nulo quando não havia resposta.</param>
public sealed record ComprovanteDoEnvio(
    Guid Id, Guid InscricaoId, Guid? ConvocacaoId, string? FormularioCodigo, DateTimeOffset Instante, VinculoVerificado? Vinculo);

/// <summary>Os documentos apresentados, os arquivos deles e o que listam os comprovantes pedidos.</summary>
public sealed record DocumentosDosEnvios(
    IReadOnlyList<ApresentacaoDeDocumento> Apresentacoes, IReadOnlyList<ArquivoDaApresentacao> Arquivos,
    IReadOnlyList<DocumentosComprovados> Comprovados)
{
    /// <summary>Os arquivos que constam de algum dos comprovantes da inscrição.</summary>
    internal ArquivosDosComprovantes ComprovadosDe(Guid inscricaoId) =>
        new(Comprovados.Where(comprovante => comprovante.InscricaoId == inscricaoId).SelectMany(static comprovante => comprovante.Documentos));
}

/// <summary>Os documentos que um comprovante da inscrição lista.</summary>
public sealed record DocumentosComprovados(Guid InscricaoId, IReadOnlyList<DocumentoDoComprovante> Documentos);
