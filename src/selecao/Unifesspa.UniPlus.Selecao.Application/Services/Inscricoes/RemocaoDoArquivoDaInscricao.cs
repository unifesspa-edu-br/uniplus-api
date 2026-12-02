namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ValueObjects;

using Kernel.Results;

/// <summary>Retira o arquivo ou agenda sua limpeza conforme o estado do formulário.</summary>
public sealed class RemocaoDoArquivoDaInscricao(
    IInscricaoRepository inscricoes, IDocumentoDaInscricaoRepository documentos,
    ICorrecaoPendenteRepository repositorioDeCorrecoes, PrazoDoFormularioResolver prazo, PeriodoDaInscricaoResolver periodo, TimeProvider timeProvider)
{
    public async Task<Result> RemoverAsync(Inscricao inscricao, ArquivoDaApresentacao arquivo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        ArgumentNullException.ThrowIfNull(arquivo);
        CorrecoesDaInscricao correcoes = await repositorioDeCorrecoes.ObterDaInscricaoAsync(inscricao.Id, cancellationToken).ConfigureAwait(false);
        string? codigo = await FormularioAsync(inscricao, arquivo, correcoes, cancellationToken).ConfigureAwait(false);
        if (codigo is null) return Result.Failure(AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado);
        bool enviado = correcoes.RecebeCorrecao(codigo);
        if (enviado && await prazo.ConferirAsync(inscricao.ProcessoSeletivoId, CodigoDoFormulario.Criar(codigo).Value!, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false) is { } recusa)
            return Result.Failure(recusa);
        if (!enviado && (await periodo.ConferirAsync(inscricao.ProcessoSeletivoId, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false))?.Recusa is { } foraDoPeriodo)
            return Result.Failure(foraDoPeriodo);
        if (!await inscricoes.TentarAvancarRevisaoAsync(inscricao.Id, inscricao.Revisao, apenasRascunho: !enviado, cancellationToken).ConfigureAwait(false))
            return Result.Failure(AcessoAoDocumentoDaInscricao.InscricaoAlterada);
        return await AplicarAsync(inscricao, arquivo, correcoes, codigo, enviado, cancellationToken).ConfigureAwait(false);
    }

    private async Task<string?> FormularioAsync(Inscricao inscricao, ArquivoDaApresentacao arquivo, CorrecoesDaInscricao correcoes, CancellationToken cancellationToken)
    {
        Guid? preenchimentoId = arquivo.ApresentacaoId is { } id
            ? (await documentos.ObterApresentacaoAsync(id, cancellationToken).ConfigureAwait(false))?.PreenchimentoId
            : await PreenchimentoDaCorrecaoAsync(inscricao.Id, arquivo, correcoes, cancellationToken).ConfigureAwait(false);
        return preenchimentoId is { } preenchimento
            ? await documentos.ObterFormularioDoPreenchimentoAsync(preenchimento, cancellationToken).ConfigureAwait(false) : null;
    }

    private async Task<Guid?> PreenchimentoDaCorrecaoAsync(Guid inscricaoId, ArquivoDaApresentacao arquivo, CorrecoesDaInscricao correcoes, CancellationToken cancellationToken)
    {
        IReadOnlyList<ApresentacaoDaCorrecaoPendente> documentosDaCorrecao = await documentos.ListarDocumentosDaCorrecaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        Guid? correcaoId = documentosDaCorrecao.SingleOrDefault(d => d.Id == arquivo.ApresentacaoDaCorrecaoPendenteId)?.CorrecaoPendenteId;
        return correcoes.Todas.SingleOrDefault(c => c.Id == correcaoId)?.PreenchimentoId;
    }

    private async Task<Result> AplicarAsync(Inscricao inscricao, ArquivoDaApresentacao arquivo, CorrecoesDaInscricao correcoes, string codigo, bool enviado, CancellationToken cancellationToken)
    {
        if (enviado && arquivo.ApresentacaoId is not null)
            correcoes.MarcarRetirada(codigo, arquivo.Id, inscricao.Formulario);
        else
        {
            await documentos.RemoverArquivoAsync(arquivo, cancellationToken).ConfigureAwait(false);
            await AgendaDeLimpezaDoArquivoDoCandidato.AgendarAsync(documentos, arquivo, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        }
        if (enviado) await repositorioDeCorrecoes.GravarAsync(correcoes, cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
