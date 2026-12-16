namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Reenvia o convite, só a quem está ativo e com o aceite pendente, e cancela o aviso anterior ainda não iniciado.</summary>
public static class ReenviarConviteDoAssinanteCommandHandler
{
    public static Task<(Result<AssinanteDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        ReenviarConviteDoAssinanteCommand command,
        IRepositorioDosAssinantes repositorio,
        ConviteDeAceiteDoAssinante convite,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return AcaoSobreAssinante.ExecutarAsync(
            repositorio, command.UnidadeId, command.Id, command.VersaoEsperada,
            pessoa => ReenviarAsync(pessoa, repositorio, convite, unitOfWork, cancellationToken), cancellationToken);
    }

    private static async Task<(Result<AssinanteDto>, IEnumerable<object>)> ReenviarAsync(
        PessoaCadastradaParaAssinar pessoa, IRepositorioDosAssinantes repositorio, ConviteDeAceiteDoAssinante convite,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        if (!pessoa.AceitePendente)
        {
            return AcaoSobreAssinante.Recusada([new(null, RecusasDoCadastroDeAssinantes.ConviteSemPendencia)]);
        }

        Result<UnidadeView> unidade = await convite.UnidadeAtivaAsync(pessoa.UnidadeId, "unidadeId", cancellationToken).ConfigureAwait(false);
        return unidade.Value is not { } unidadeAtiva
            ? AcaoSobreAssinante.Recusada(unidade.Errors)
            : await AvisarAsync(pessoa, unidadeAtiva, repositorio, convite, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<AssinanteDto>, IEnumerable<object>)> AvisarAsync(
        PessoaCadastradaParaAssinar pessoa, UnidadeView unidade, IRepositorioDosAssinantes repositorio, ConviteDeAceiteDoAssinante convite,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        EnviarEmail aviso = await convite.PrepararAsync(pessoa, unidade, cancellationToken).ConfigureAwait(false);
        return await AcaoSobreAssinante.ConcluirAsync(pessoa, aviso, repositorio, convite, unitOfWork, cancellationToken).ConfigureAwait(false);
    }
}
