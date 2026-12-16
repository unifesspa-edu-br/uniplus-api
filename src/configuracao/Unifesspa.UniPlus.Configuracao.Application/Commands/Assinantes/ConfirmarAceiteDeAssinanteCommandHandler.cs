namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Confirma o aceite do papel pela conta autenticada. Referência desconhecida, CPF diferente, cadastro inativo, aceite
/// sem pendência (inclusive a repetição) e conta diferente da vinculada dão uma só resposta, <c>ConviteIndisponivel</c>; só
/// quem passa por elas recebe a recusa de revisão divergente. Nunca concede acesso: o aceite só vincula a conta ao cadastro.
/// </summary>
public static class ConfirmarAceiteDeAssinanteCommandHandler
{
    public static async Task<Result> Handle(
        ConfirmarAceiteDeAssinanteCommand command,
        IRepositorioDosAssinantes repositorio,
        ConviteDeAceiteDoAssinante convite,
        IUnitOfWork unitOfWork,
        TimeProvider relogio,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(convite);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(relogio);
        PessoaCadastradaParaAssinar? pessoa = await LocalizacaoDoConviteDeAssinante.LocalizarAsync(
            repositorio, command.Referencia, command.CpfDaConta, command.Emissor, command.CodigoDaConta, cancellationToken).ConfigureAwait(false);
        return pessoa is null
            ? Result.Failure(RecusasDoCadastroDeAssinantes.ConviteIndisponivel)
            : RecusaDaPrecondicao(command) is { } recusa
                ? Result.Failure(recusa)
                : await ConfirmarAsync(pessoa, command, repositorio, convite, unitOfWork, relogio, cancellationToken).ConfigureAwait(false);
    }

    // Só chega aqui quem passou pela busca do convite e pela conferência da conta: a precondição não revela se o convite existe.
    private static DomainError? RecusaDaPrecondicao(ConfirmarAceiteDeAssinanteCommand command) =>
        command.FormaDoIfMatch switch
        {
            FormaDoIfMatch.Ausente => RecusasDoCadastroDeAssinantes.PrecondicaoRequerida,
            FormaDoIfMatch.Malformada => RecusasDoCadastroDeAssinantes.PrecondicaoMalformada,
            _ => null,
        };

    private static async Task<Result> ConfirmarAsync(
        PessoaCadastradaParaAssinar pessoa, ConfirmarAceiteDeAssinanteCommand command, IRepositorioDosAssinantes repositorio,
        ConviteDeAceiteDoAssinante convite, IUnitOfWork unitOfWork, TimeProvider relogio, CancellationToken cancellationToken)
    {
        Result confirmacao = ConfirmarAceiteDaConta(pessoa, command, relogio.GetUtcNow());
        if (confirmacao.IsFailure)
        {
            return Result.Failure(RecusaDaConfirmacao(confirmacao));
        }

        await convite.CancelarEmAbertoAsync(pessoa, cancellationToken).ConfigureAwait(false);
        pessoa.EncerrarAvisoDeAceite();
        await repositorio.AtualizarAsync(pessoa, cancellationToken).ConfigureAwait(false);
        return await GravarAsync(unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static Result ConfirmarAceiteDaConta(PessoaCadastradaParaAssinar pessoa, ConfirmarAceiteDeAssinanteCommand command, DateTimeOffset agora) =>
        command is { Emissor: { } emissor, CodigoDaConta: { } codigoDaConta, RevisaoInformada: { } revisao }
            ? pessoa.ConfirmarAceite(emissor, codigoDaConta, revisao, agora)
            : Result.Failure(RecusasDoCadastroDeAssinantes.ConviteIndisponivel);

    private static DomainError RecusaDaConfirmacao(Result confirmacao) =>
        confirmacao.HasErrorCode(CadastroDeAssinantesErrorCodes.RevisaoDoAceiteDivergente)
            ? RecusasDoCadastroDeAssinantes.PrecondicaoFalhou
            : RecusasDoCadastroDeAssinantes.ConviteIndisponivel;

    private static async Task<Result> GravarAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (Exception ex) when (ConstraintVioladaNaGravacao.NomeDaConstraintViolada(ex) == RestricoesDoBanco.CadastroDeAssinantesConta)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.Failure(RecusasDoCadastroDeAssinantes.ConviteIndisponivel);
        }
    }
}
