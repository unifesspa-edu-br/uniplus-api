namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Domain.ValueObjects;
using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;

/// <summary>
/// O que os passos do documento da inscrição conferem antes de tudo. No envio: a inscrição ativa é a do dono
/// do token e, para o rascunho, as inscrições estão abertas. Na leitura do que já foi enviado: o arquivo é do dono do token. Quem não tem inscrição no processo recebe a
/// mesma recusa de quem pede um arquivo que não é dele: nada revela dado de outra pessoa.
/// </summary>
public sealed class AcessoAoDocumentoDaInscricao(
    IConsultasDaInscricaoDoDono inscricaoRepository, IDocumentoDaInscricaoRepository documentoRepository,
    IUserContext userContext, PeriodoDaInscricaoResolver periodo, TimeProvider timeProvider, InscricaoDoDono inscricaoDoDono)
{
    public async Task<Result<Inscricao>> ResolverInscricaoAsync(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        Result<Inscricao> doDono = await ResolverInscricaoParaRemocaoAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (doDono.IsFailure)
        {
            return doDono;
        }
        if (!doDono.Value!.EhRascunho) return doDono;
        DomainError? foraDoPeriodo = (await periodo.ConferirAsync(processoSeletivoId, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false))?.Recusa;
        return foraDoPeriodo is not null ? Result<Inscricao>.Failure(foraDoPeriodo) : doDono;
    }

    public async Task<Result<Inscricao>> ResolverInscricaoParaRemocaoAsync(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        Result<Inscricao> doDono = await ResolverInscricaoDoDonoAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (doDono.IsFailure) return doDono;
        DomainError? cancelada = doDono.Value!.ConferirNaoCancelada();
        return cancelada is null ? doDono : Result<Inscricao>.Failure(cancelada);
    }

    private async Task<Result<Inscricao>> ResolverInscricaoDoDonoAsync(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        Result<Cpf> cpf = CpfDoToken(userContext);
        if (cpf.IsFailure)
        {
            return Result<Inscricao>.Failure(cpf.Error!);
        }
        return await inscricaoDoDono.ObterUltimaAsync(processoSeletivoId, cpf.Value!, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// O arquivo da inscrição, ou a recusa neutra: o arquivo inexistente, o de outra inscrição e o de recurso
    /// são indistinguíveis.
    /// </summary>
    public async Task<Result<ArquivoDaApresentacao>> ResolverArquivoAsync(
        Guid arquivoId, Inscricao inscricao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);

        ArquivoDaApresentacao? arquivo = await documentoRepository.ObterArquivoDaInscricaoAsync(arquivoId, cancellationToken).ConfigureAwait(false);
        return arquivo is null || arquivo.InscricaoId != inscricao.Id
            ? Result<ArquivoDaApresentacao>.Failure(ArquivoNaoEncontrado)
            : Result<ArquivoDaApresentacao>.Success(arquivo);
    }

    /// <summary>
    /// O arquivo do dono do token, em qualquer situação da inscrição: ler o que já foi enviado não depende do
    /// período nem de a inscrição estar ativa — o candidato que cancelou continua podendo baixar o que enviou.
    /// O dono é o <c>contaId</c> e o CPF do token juntos, como nas demais leituras. O arquivo inexistente, o de outro
    /// processo, o de outra pessoa e o de recurso recebem a mesma recusa.
    /// </summary>
    public async Task<Result<ArquivoDaApresentacao>> ResolverArquivoDoDonoAsync(
        Guid processoSeletivoId, Guid arquivoId, CancellationToken cancellationToken)
    {
        Result<Cpf> cpf = CpfDoToken(userContext);
        return cpf.IsFailure
            ? Result<ArquivoDaApresentacao>.Failure(cpf.Error!)
            : await ResolverArquivoDoCpfAsync(processoSeletivoId, arquivoId, cpf.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ArquivoDaApresentacao>> ResolverArquivoDoCpfAsync(
        Guid processoSeletivoId, Guid arquivoId, Cpf cpf, CancellationToken cancellationToken)
    {
        string? conta = userContext.UserId;
        if (string.IsNullOrWhiteSpace(conta) || !await inscricaoRepository
            .ExisteArquivoDoDonoAsync(arquivoId, processoSeletivoId, cpf, conta, cancellationToken).ConfigureAwait(false))
        {
            return Result<ArquivoDaApresentacao>.Failure(ArquivoNaoEncontrado);
        }
        ArquivoDaApresentacao? arquivo = await documentoRepository.ObterArquivoDaInscricaoAsync(arquivoId, cancellationToken).ConfigureAwait(false);
        return arquivo is null ? Result<ArquivoDaApresentacao>.Failure(ArquivoNaoEncontrado) : Result<ArquivoDaApresentacao>.Success(arquivo);
    }

    private static Result<Cpf> CpfDoToken(IUserContext userContext)
    {
        if (userContext.Cpf is not { } cpfDoToken)
        {
            return Result<Cpf>.Failure(new DomainError(
                "Inscricao.CpfAusenteNoToken",
                "O token não traz o claim cpf — só um candidato autenticado com CPF acessa os documentos da inscrição."));
        }

        Result<Cpf> cpf = Cpf.Criar(cpfDoToken);
        return cpf.IsFailure
            ? Result<Cpf>.Failure(new DomainError("Inscricao.CpfAusenteNoToken", "O claim cpf do token não é um CPF válido."))
            : cpf;
    }

    public static DomainError ArquivoNaoEncontrado { get; } = new(
        DocumentoDaInscricaoErrorCodes.ArquivoNaoEncontrado, "Arquivo não encontrado nesta inscrição.");

    /// <summary>A inscrição mudou entre a leitura e a gravação (envio, cancelamento ou outro arquivo em curso).</summary>
    public static DomainError InscricaoAlterada { get; } = new(
        DocumentoDaInscricaoErrorCodes.InscricaoAlterada,
        "A inscrição mudou enquanto o arquivo era processado. Consulte a inscrição e tente de novo.");
}
