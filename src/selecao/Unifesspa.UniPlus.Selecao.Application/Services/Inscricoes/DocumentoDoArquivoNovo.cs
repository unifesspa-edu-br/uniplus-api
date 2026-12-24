namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Commands.DocumentosDaInscricao;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Results;

public sealed class DocumentoDoArquivoNovo(IDocumentoDaInscricaoRepository documentoRepository, ICorrecaoPendenteRepository correcoesRepository, TimeProvider timeProvider)
{
    private static string? MembroDaExigencia(ExigenciaDaInscricao.Localizada localizada, string? membro) =>
        localizada.GrupoRepetido is null ? null : membro;

    internal async Task GravarArquivoAsync(ArquivoDaApresentacao arquivo, CorrecoesDaInscricao correcoes, CancellationToken cancellationToken)
    {
        if (correcoes.Novas.Count > 0 || correcoes.Alteradas.Count > 0)
            await correcoesRepository.GravarAsync(correcoes, cancellationToken).ConfigureAwait(false);
        await documentoRepository.AdicionarArquivoAsync(arquivo, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<Result> ConferirPedidoAsync(Inscricao inscricao, CorrecoesDaInscricao correcoes,
        ExigenciaDaInscricao.Localizada localizada, string? membro, Guid id, CancellationToken cancellationToken)
    {
        if (correcoes.RecebeCorrecao(localizada.Exigencia.FormularioCodigo.Valor))
        {
            IReadOnlyList<ApresentacaoDaCorrecaoPendente> documentos = await documentoRepository.ListarDocumentosDaCorrecaoAsync(inscricao.Id, cancellationToken).ConfigureAwait(false);
            if (documentos.Any(d => d.Id == id && d.ExigenciaId == localizada.Exigencia.Id && string.Equals(d.MembroId, MembroDaExigencia(localizada, membro), StringComparison.Ordinal)))
                return Result.Success();
        }
        Result<ApresentacaoDeDocumento> enviada = await ConferirAsync(inscricao, localizada.Exigencia.Id, localizada.GrupoRepetido, membro, id, cancellationToken).ConfigureAwait(false);
        return enviada.IsSuccess ? Result.Success() : Result.Failure(enviada.Error!);
    }

    internal async Task<Result<DocumentoDoArquivo>> ResolverDocumentoAsync(PedidoDeEnvioCompleto pedido, Inscricao inscricao,
        CorrecoesDaInscricao correcoes, ExigenciaDaInscricao.Localizada localizada, ConfiguracaoAvaliavel configuracao, CancellationToken cancellationToken)
    {
        if (correcoes.RecebeCorrecao(localizada.Exigencia.FormularioCodigo.Valor))
            return Result<DocumentoDoArquivo>.Success(await ResolverCorrecaoAsync(inscricao, correcoes, localizada, pedido.OcorrenciaId, cancellationToken).ConfigureAwait(false));
        (Result<ApresentacaoDeDocumento> apresentacao, bool nova) = await ResolverAsync(pedido, inscricao, localizada, configuracao, cancellationToken).ConfigureAwait(false);
        if (apresentacao.IsFailure) return Result<DocumentoDoArquivo>.Failure(apresentacao.Error!);
        if (nova) await documentoRepository.AdicionarApresentacaoAsync(apresentacao.Value!, cancellationToken).ConfigureAwait(false);
        return Result<DocumentoDoArquivo>.Success(DocumentoDoArquivo.DoPreenchimento(apresentacao.Value!.Id));
    }

    private async Task<DocumentoDoArquivo> ResolverCorrecaoAsync(Inscricao inscricao, CorrecoesDaInscricao correcoes,
        ExigenciaDaInscricao.Localizada localizada, string? ocorrencia, CancellationToken cancellationToken)
    {
        CorrecaoPendente correcao = correcoes.DoFormulario(localizada.Exigencia.FormularioCodigo.Valor, inscricao.Formulario);
        string? membro = MembroDaExigencia(localizada, ocorrencia);
        ApresentacaoDaCorrecaoPendente? documento = await documentoRepository.ObterDocumentoDaCorrecaoAsync(correcao.Id, localizada.Exigencia.Id, membro, cancellationToken).ConfigureAwait(false);
        if (documento is null)
        {
            documento = ApresentacaoDaCorrecaoPendente.Criar(correcao.Id, localizada.Exigencia, membro);
            await documentoRepository.AdicionarDocumentoDaCorrecaoAsync(documento, cancellationToken).ConfigureAwait(false);
        }
        return DocumentoDoArquivo.DaCorrecaoPendente(documento.Id);
    }

    internal async Task<(Result<ApresentacaoDeDocumento>, bool)> ResolverAsync(
        PedidoDeEnvioCompleto pedido, Inscricao inscricao, ExigenciaDaInscricao.Localizada localizada, ConfiguracaoAvaliavel configuracao, CancellationToken cancellationToken)
    {
        string? membro = MembroDaExigencia(localizada, pedido.OcorrenciaId);
        if (pedido.ApresentacaoId is { } id)
        {
            return (await ConferirAsync(inscricao, pedido.ExigenciaId, localizada.GrupoRepetido, membro, id, cancellationToken).ConfigureAwait(false), false);
        }
        return await ResolverApresentacaoVigenteAsync(pedido, inscricao, localizada, configuracao, membro, cancellationToken).ConfigureAwait(false);
    }

    private async Task<(Result<ApresentacaoDeDocumento>, bool)> ResolverApresentacaoVigenteAsync(
        PedidoDeEnvioCompleto pedido, Inscricao inscricao, ExigenciaDaInscricao.Localizada localizada,
        ConfiguracaoAvaliavel configuracao, string? membro, CancellationToken cancellationToken)
    {
        ApresentacaoDeDocumento? existente = await documentoRepository.ObterApresentacaoVigenteAsync(
            inscricao.Id, pedido.ExigenciaId, localizada.GrupoRepetido, membro, cancellationToken).ConfigureAwait(false);
        if (existente is not null)
        {
            return (Result<ApresentacaoDeDocumento>.Success(existente), false);
        }
        Guid preenchimento = await ObterOuCriarPreenchimentoAsync(inscricao, localizada.Exigencia, configuracao, cancellationToken).ConfigureAwait(false);
        return (ApresentacaoDeDocumento.Criar(inscricao.Id, preenchimento, localizada.Exigencia, localizada.GrupoRepetido, membro), true);
    }

    private async Task<Guid> ObterOuCriarPreenchimentoAsync(
        Inscricao inscricao, DocumentoExigido exigencia, ConfiguracaoAvaliavel configuracao, CancellationToken cancellationToken)
    {
        string codigo = exigencia.FormularioCodigo.Valor;
        Guid? existente = await documentoRepository.ObterPreenchimentoAsync(inscricao.Id, codigo, cancellationToken).ConfigureAwait(false);
        if (existente is { } id)
        {
            return id;
        }
        string fase = configuracao.Fases.Single(f => f.Id == exigencia.ExigidoNaFaseId).Chave.Valor;
        return await documentoRepository.CriarPreenchimentoAsync(
            inscricao.Id, codigo, fase, inscricao.Formulario.VersaoFormularioId, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);
    }

    internal async Task<Result<ApresentacaoDeDocumento>> ConferirAsync(
        Inscricao inscricao, Guid exigenciaId, string? grupoCodigo, string? membroId, Guid id, CancellationToken cancellationToken)
    {
        ApresentacaoDeDocumento? existente = await documentoRepository.ObterApresentacaoAsync(id, cancellationToken).ConfigureAwait(false);
        return existente is not null && existente.RecursoId is null && existente.InscricaoId == inscricao.Id && existente.ExigenciaId == exigenciaId
            && string.Equals(existente.GrupoCodigo, grupoCodigo, StringComparison.Ordinal)
            && string.Equals(existente.MembroId, string.IsNullOrWhiteSpace(membroId) ? null : membroId, StringComparison.Ordinal)
                ? Result<ApresentacaoDeDocumento>.Success(existente)
                : Result<ApresentacaoDeDocumento>.Failure(new DomainError(
                    DocumentoDaInscricaoErrorCodes.ApresentacaoNaoEncontrada, "Apresentação não encontrada para esta exigência."));
    }

}
