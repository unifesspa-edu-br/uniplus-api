namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TermosConsentimento;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Recusa a exclusão de termo exigido por processo seletivo não excluído antes de verificar versão promovida (ADR-0061, emenda de 2026-12-04).</summary>
public static class RemoverTermoConsentimentoCommandHandler
{
    private const int LimiteDeProcessos = 5;

    public static async Task<Result> Handle(
        RemoverTermoConsentimentoCommand command, ITermoConsentimentoRepository repository,
        IProcessosQueCitamCadastroReader reader, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        TermoConsentimento? termo = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        return termo is null
            ? Result.Failure(new DomainError(TermoConsentimentoErrorCodes.NaoEncontrado, "Termo de consentimento não encontrado."))
            : await RemoverSeNaoExigidoAsync(termo, repository, reader, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> RemoverSeNaoExigidoAsync(
        TermoConsentimento termo, ITermoConsentimentoRepository repository, IProcessosQueCitamCadastroReader reader,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ProcessosQueCitamCadastro processos = await reader.ListarAsync(CadastroCitadoPorProcesso.TermoDeConsentimento, termo.Id, LimiteDeProcessos, cancellationToken).ConfigureAwait(false);
        DomainError? recusa = Recusa(termo, processos);
        if (recusa is not null)
            return Result.Failure(recusa);

        repository.Remover(termo);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private static DomainError? Recusa(TermoConsentimento termo, ProcessosQueCitamCadastro processos)
    {
        if (processos.Total > 0)
            return new DomainError(TermoConsentimentoErrorCodes.RemocaoBloqueadaPorProcessoSeletivo,
                $"O termo de consentimento {termo.Codigo.Valor} não pode ser excluído porque é exigido por {processos.Relacao()}. Retire a exigência dos processos ou exclua-os, quando permitido.");
        if (termo.Versoes.Count > 0)
            return new DomainError(TermoConsentimentoErrorCodes.RemocaoBloqueadaComVersaoPromovida,
                "Termo com ao menos uma versão promovida não pode ser removido — edite o rascunho e promova uma nova versão.");
        return null;
    }
}
