namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Desativa o cadastro: a pessoa deixa de poder confirmar o aceite e de ser escolhida, e o aceite dado fica.</summary>
public static class DesativarAssinanteCommandHandler
{
    public static Task<(Result<AssinanteDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        DesativarAssinanteCommand command,
        IRepositorioDosAssinantes repositorio,
        ConviteDeAceiteDoAssinante convite,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return AcaoSobreAssinante.ExecutarAsync(
            repositorio, command.UnidadeId, command.Id, command.IfMatch,
            pessoa => DesativarAsync(pessoa, repositorio, convite, unitOfWork, cancellationToken), cancellationToken);
    }

    private static async Task<(Result<AssinanteDto>, IEnumerable<object>)> DesativarAsync(
        PessoaCadastradaParaAssinar pessoa, IRepositorioDosAssinantes repositorio, ConviteDeAceiteDoAssinante convite,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result desativacao = pessoa.Desativar();
        if (desativacao.IsFailure)
        {
            return AcaoSobreAssinante.Recusada(desativacao.Errors);
        }

        await convite.CancelarEmAbertoAsync(pessoa, cancellationToken).ConfigureAwait(false);
        return await AcaoSobreAssinante.ConcluirAsync(pessoa, null, repositorio, convite, unitOfWork, cancellationToken).ConfigureAwait(false);
    }
}
