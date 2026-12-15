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
            pessoa => ReativarAsync(pessoa, convite, unitOfWork, cancellationToken), cancellationToken);
    }

    private static async Task<(Result<AssinanteDto>, IEnumerable<object>)> ReativarAsync(
        PessoaCadastradaParaAssinar pessoa, ConviteDeAceiteDoAssinante convite, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        UnidadeView? unidade = await convite.UnidadeAtivaAsync(pessoa.UnidadeId, cancellationToken).ConfigureAwait(false);
        return unidade is null
            ? AcaoSobreAssinante.Recusada([RecusasDoCadastroDeAssinantes.UnidadeNaoAtiva("unidadeId")])
            : await AplicarAsync(pessoa, unidade, convite, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<AssinanteDto>, IEnumerable<object>)> AplicarAsync(
        PessoaCadastradaParaAssinar pessoa, UnidadeView unidade, ConviteDeAceiteDoAssinante convite, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result reativacao = pessoa.Reativar();
        if (reativacao.IsFailure)
        {
            return AcaoSobreAssinante.Recusada(reativacao.Errors);
        }

        EnviarEmail aviso = await convite.PrepararAsync(pessoa, unidade, cancellationToken).ConfigureAwait(false);
        return await AcaoSobreAssinante.ConcluirAsync(pessoa, aviso, convite, unitOfWork, cancellationToken).ConfigureAwait(false);
    }
}
