namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Altera nome e contatos conservando o aceite. Trocar o e-mail de quem ainda não confirmou refaz o aviso para o endereço
/// novo e cancela o anterior.
/// </summary>
public static class AlterarNomeEContatosDoAssinanteCommandHandler
{
    public static Task<(Result<AssinanteDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        AlterarNomeEContatosDoAssinanteCommand command,
        IRepositorioDosAssinantes repositorio,
        ConviteDeAceiteDoAssinante convite,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        DeclaracaoDoCadastroDeAssinante declaracao = DeclaracaoDoCadastroDeAssinante.ConferirAlteracao(command.Nome, command.Email, command.Telefone);
        return AcaoSobreAssinante.ExecutarAsync(
            repositorio, command.UnidadeId, command.Id, command.VersaoEsperada,
            pessoa => AlterarAsync(pessoa, command, declaracao, repositorio, convite, unitOfWork, cancellationToken), cancellationToken);
    }

    private static async Task<(Result<AssinanteDto>, IEnumerable<object>)> AlterarAsync(
        PessoaCadastradaParaAssinar pessoa, AlterarNomeEContatosDoAssinanteCommand command, DeclaracaoDoCadastroDeAssinante declaracao,
        IRepositorioDosAssinantes repositorio, ConviteDeAceiteDoAssinante convite,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        if (declaracao.Recusas.Count > 0)
        {
            return AcaoSobreAssinante.Recusada(declaracao.Recusas);
        }

        bool refazAviso = pessoa.AceitePendente && declaracao.Email is not null && declaracao.Email != pessoa.Email;
        return refazAviso
            ? await AlterarComAvisoAsync(pessoa, command, declaracao, repositorio, convite, unitOfWork, cancellationToken).ConfigureAwait(false)
            : await AplicarAsync(pessoa, pessoa.AlterarNomeOuContatos(command.Nome, declaracao.Email, declaracao.Telefone), null, repositorio, convite, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<AssinanteDto>, IEnumerable<object>)> AlterarComAvisoAsync(
        PessoaCadastradaParaAssinar pessoa, AlterarNomeEContatosDoAssinanteCommand command, DeclaracaoDoCadastroDeAssinante declaracao,
        IRepositorioDosAssinantes repositorio, ConviteDeAceiteDoAssinante convite, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result<UnidadeView> unidade = await convite.UnidadeAtivaAsync(pessoa.UnidadeId, "unidadeId", cancellationToken).ConfigureAwait(false);
        return unidade.Value is not { } unidadeAtiva
            ? AcaoSobreAssinante.Recusada(unidade.Errors)
            : await AplicarAsync(pessoa, pessoa.AlterarNomeOuContatos(command.Nome, declaracao.Email, declaracao.Telefone), unidadeAtiva, repositorio, convite, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<AssinanteDto>, IEnumerable<object>)> AplicarAsync(
        PessoaCadastradaParaAssinar pessoa, Result alteracao, UnidadeView? unidade, IRepositorioDosAssinantes repositorio, ConviteDeAceiteDoAssinante convite,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        if (alteracao.IsFailure)
        {
            return AcaoSobreAssinante.Recusada(alteracao.Errors);
        }

        EnviarEmail? aviso = unidade is null ? null : await convite.PrepararAsync(pessoa, unidade, cancellationToken).ConfigureAwait(false);
        return await AcaoSobreAssinante.ConcluirAsync(pessoa, aviso, repositorio, convite, unitOfWork, cancellationToken).ConfigureAwait(false);
    }
}
