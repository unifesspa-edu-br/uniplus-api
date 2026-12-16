namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Reativa o cadastro, abre um aceite novo e envia o convite à pessoa.</summary>
public static class ReativarAssinanteCommandHandler
{
    public static Task<(Result<AssinanteDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        ReativarAssinanteCommand command,
        IRepositorioDosAssinantes repositorio,
        ConviteDeAceiteDoAssinante convite,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return AcaoSobreAssinante.ExecutarAsync(
            repositorio, command.UnidadeId, command.Id, command.VersaoEsperada,
            pessoa => ReativarAsync(pessoa, repositorio, convite, unitOfWork, cancellationToken), cancellationToken);
    }

    private static async Task<(Result<AssinanteDto>, IEnumerable<object>)> ReativarAsync(
        PessoaCadastradaParaAssinar pessoa, IRepositorioDosAssinantes repositorio, ConviteDeAceiteDoAssinante convite,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result<UnidadeView> unidade = await convite.UnidadeAtivaAsync(pessoa.UnidadeId, "unidadeId", cancellationToken).ConfigureAwait(false);
        return unidade.Value is not { } unidadeAtiva
            ? AcaoSobreAssinante.Recusada(unidade.Errors)
            : await AplicarAsync(pessoa, unidadeAtiva, repositorio, convite, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<AssinanteDto>, IEnumerable<object>)> AplicarAsync(
        PessoaCadastradaParaAssinar pessoa, UnidadeView unidade, IRepositorioDosAssinantes repositorio, ConviteDeAceiteDoAssinante convite,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result reativacao = pessoa.Reativar();
        if (reativacao.IsFailure)
        {
            return AcaoSobreAssinante.Recusada(reativacao.Errors);
        }

        EnviarEmail aviso = await convite.PrepararAsync(pessoa, unidade, cancellationToken).ConfigureAwait(false);
        return await AcaoSobreAssinante.ConcluirAsync(pessoa, aviso, repositorio, convite, unitOfWork, cancellationToken).ConfigureAwait(false);
    }
}
