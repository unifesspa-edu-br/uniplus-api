namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Lê o que as inscrições já enviaram: os formulários, os comprovantes e os documentos. O que está em rascunho, a correção que ainda não
/// foi enviada e o que pertence a um recurso não entram. Não autoriza: quem chama já decidiu e registrou o acesso (ADR-0078).
/// </summary>
public interface ILeitorDosEnviosDasInscricoes
{
    /// <summary>Os formulários enviados na inscrição e em cada convocação dela, com os comprovantes, sem nenhuma resposta.</summary>
    Task<EnviosDasInscricoes> ListarAsync(IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken);

    /// <summary>Os documentos que pertencem aos envios informados, com os arquivos de cada um em qualquer situação.</summary>
    Task<DocumentosDosEnvios> ListarDocumentosAsync(IReadOnlyCollection<Guid> preenchimentoIds, CancellationToken cancellationToken);
}

/// <summary>Os formulários enviados e os comprovantes de várias inscrições.</summary>
public sealed record EnviosDasInscricoes(IReadOnlyList<FormularioEnviado> Formularios, IReadOnlyList<ComprovanteDoEnvio> Comprovantes)
{
    /// <summary>Os comprovantes do que a inscrição enviou na convocação; vazio quando nela nada foi enviado.</summary>
    internal IEnumerable<ComprovanteDoEnvio> ComprovantesDaConvocacao(Guid inscricaoId, Guid convocacaoId) =>
        Comprovantes.Where(comprovante => comprovante.InscricaoId == inscricaoId && comprovante.ConvocacaoId == convocacaoId);
}

/// <param name="ConvocacaoId">A convocação para a qual o formulário foi enviado; nula quando ele é da inscrição.</param>
public sealed record FormularioEnviado(Guid PreenchimentoId, Guid InscricaoId, Guid? ConvocacaoId, string FormularioCodigo);

/// <param name="ConvocacaoId">A convocação do envio; nula quando o comprovante é o da inscrição.</param>
/// <param name="FormularioCodigo">O formulário enviado para a convocação; nulo no da inscrição, que comprova todos os formulários dela.</param>
public sealed record ComprovanteDoEnvio(Guid Id, Guid InscricaoId, Guid? ConvocacaoId, string? FormularioCodigo, DateTimeOffset Instante);

/// <summary>Os documentos apresentados e os arquivos deles.</summary>
public sealed record DocumentosDosEnvios(IReadOnlyList<ApresentacaoDeDocumento> Apresentacoes, IReadOnlyList<ArquivoDaApresentacao> Arquivos);
