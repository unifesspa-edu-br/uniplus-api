namespace Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;

using System.Security.Cryptography;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.ArquivosEnviados;

/// <summary>
/// O passo 3 do envio direto, comum ao modelo de documento e ao documento a publicar: lê o arquivo
/// do armazenamento, valida o conteúdo contra o formato declarado, calcula o SHA-256 no servidor,
/// reivindica a confirmação e grava a cópia. Quem confirma só decide as recusas que carregam
/// o nome do próprio arquivo e persiste o registro depois. Só para o arquivo do administrador.
/// </summary>
public static class ConfirmacaoDoArquivoEnviado
{
    /// <summary>As recusas que o pipeline não conhece, porque o código de erro é de cada arquivo.</summary>
    public sealed record Recusas(DomainError ObjetoNaoEncontrado, DomainError TamanhoExcedido, DomainError StatusInvalido);

    /// <summary>
    /// Confirma o arquivo em memória; quem chama grava o registro (<c>Atualizar</c> e
    /// <c>SalvarAlteracoes</c>) em seguida.
    /// </summary>
    public static async Task<Result> ConfirmarAsync(
        IArquivoEnviado arquivo,
        long tamanhoMaximoBytes,
        Recusas recusas,
        IArquivoConfirmadoPeloServidorRepository repositorio,
        IArquivoArmazenadoStorage storage,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        ArgumentNullException.ThrowIfNull(recusas);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(clock);
        ArquivoEnviadoLido lido = await LeituraDoArquivoEnviado
            .LerAsync(storage, arquivo.ObjectKey, tamanhoMaximoBytes, cancellationToken).ConfigureAwait(false);
        Result validacao = ValidarLeitura(arquivo, lido, recusas);
        return validacao.IsFailure
            ? validacao
            : await ReivindicarEGravarAsync(arquivo, lido, recusas, repositorio, storage, clock, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> ReivindicarEGravarAsync(
        IArquivoEnviado arquivo, ArquivoEnviadoLido lido, Recusas recusas, IArquivoConfirmadoPeloServidorRepository repositorio,
        IArquivoArmazenadoStorage storage, TimeProvider clock, CancellationToken cancellationToken)
    {
        string hashSha256 = Convert.ToHexStringLower(SHA256.HashData(lido.Conteudo));
        if (!await repositorio.TentarReivindicarConfirmacaoAsync(arquivo.Id, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure(recusas.StatusInvalido);
        }

        Confirmar(arquivo, lido, hashSha256, clock);
        await storage.SalvarConteudoSeladoAsync(arquivo.ObjectKeyConfirmado!, lido.Conteudo, arquivo.TipoDeMidia, cancellationToken)
            .ConfigureAwait(false);
        return Result.Success();
    }

    private static Result ValidarLeitura(IArquivoEnviado arquivo, ArquivoEnviadoLido lido, Recusas recusas)
    {
        if (lido.Situacao == SituacaoDoArquivoEnviado.Ausente)
        {
            return Result.Failure(recusas.ObjetoNaoEncontrado);
        }

        if (lido.Situacao == SituacaoDoArquivoEnviado.Excedido)
        {
            return Result.Failure(recusas.TamanhoExcedido);
        }

        return arquivo.ValidarConteudo(lido.Conteudo.LongLength, lido.ContentType, lido.Conteudo);
    }

    private static void Confirmar(IArquivoEnviado arquivo, ArquivoEnviadoLido lido, string hashSha256, TimeProvider clock)
    {
        Result confirmacao = arquivo.Confirmar(lido.Conteudo.LongLength, hashSha256, clock);
        if (confirmacao.IsFailure)
        {
            throw new InvalidOperationException(
                $"A confirmação do arquivo {arquivo.Id} falhou após a reivindicação atômica ({confirmacao.Error!.Code}); revertendo a transação.");
        }
    }
}
