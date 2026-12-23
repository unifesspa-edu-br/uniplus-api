namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Results;

/// <summary>Retira o arquivo ou agenda sua limpeza conforme o estado do formulário.</summary>
public sealed class RemocaoDoArquivoDaInscricao(
    IInscricaoRepository inscricoes, IDocumentoDaInscricaoRepository documentos, IArquivosAApagarRepository arquivosAApagar,
    ICorrecaoPendenteRepository repositorioDeCorrecoes, DocumentosEnviadosDaInscricao enviados, TimeProvider timeProvider)
{
    public async Task<Result> RemoverAsync(Inscricao inscricao, ArquivoDaApresentacao arquivo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        ArgumentNullException.ThrowIfNull(arquivo);
        CorrecoesDaInscricao correcoes = await repositorioDeCorrecoes.ObterDaInscricaoAsync(inscricao.Id, cancellationToken).ConfigureAwait(false);
        ArquivosDaInscricao arquivos = await enviados.CarregarParaOCandidatoAsync(inscricao, correcoes, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return await RemoverAsync(inscricao, arquivo, correcoes, arquivos, inscricao.Formulario, cancellationToken).ConfigureAwait(false);
    }

    // Para quem já carregou as correções e os arquivos, com a permissão do preenchimento de onde o arquivo é retirado.
    internal async Task<Result> RemoverAsync(Inscricao inscricao, ArquivoDaApresentacao arquivo, CorrecoesDaInscricao correcoes,
        ArquivosDaInscricao arquivos, FormularioDaInscricao enviadoDoFormulario, CancellationToken cancellationToken)
    {
        string? codigo = arquivos.FormularioDe(arquivo);
        if (codigo is null) return Result.Failure(AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado);
        if (arquivos.JaSaiuDaInscricao(arquivo)) return Result.Success();
        if (arquivos.RecusaDaAlteracao(arquivo) is { } recusa) return Result.Failure(recusa);
        bool enviado = correcoes.RecebeCorrecao(codigo);
        if (!await inscricoes.TentarAvancarRevisaoAsync(inscricao.Id, inscricao.Revisao, apenasRascunho: inscricao.EhRascunho, cancellationToken).ConfigureAwait(false))
            return Result.Failure(AcessoAoDocumentoDaInscricao.InscricaoAlterada);
        return await AplicarAsync(enviadoDoFormulario, arquivo, correcoes, codigo, enviado, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> AplicarAsync(FormularioDaInscricao enviadoDoFormulario, ArquivoDaApresentacao arquivo, CorrecoesDaInscricao correcoes, string codigo, bool enviado, CancellationToken cancellationToken)
    {
        if (enviado && arquivo.ApresentacaoId is not null)
            correcoes.MarcarRetirada(codigo, arquivo.Id, enviadoDoFormulario);
        else
        {
            await documentos.RemoverArquivoAsync(arquivo, cancellationToken).ConfigureAwait(false);
            await AgendaDeLimpezaDoArquivoDoCandidato.AgendarAsync(arquivosAApagar, arquivo, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        }
        if (enviado) await repositorioDeCorrecoes.GravarAsync(correcoes, cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
