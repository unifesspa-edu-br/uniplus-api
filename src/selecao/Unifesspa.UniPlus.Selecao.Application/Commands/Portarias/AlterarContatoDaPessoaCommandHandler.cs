namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

/// <summary>O contato é da pessoa no processo: vale para todas as portarias em que ela consta.</summary>
public sealed class AlterarContatoDaPessoaCommandHandler(
    AcessoAsPortarias acesso,
    IContatoDaPessoaNoProcessoRepository contatos,
    GravacaoDoContatoDaPessoa gravacao)
{
    public async Task<Result> Handle(AlterarContatoDaPessoaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<PessoaAberta> aberta = await acesso
            .AbrirPessoaAsync(comando.ProcessoId, comando.PortariaId, comando.PessoaId, cancellationToken)
            .ConfigureAwait(false);
        return aberta.IsFailure
            ? Result.Failure(aberta.Error!)
            : await ConferirAsync(comando, aberta.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> ConferirAsync(
        AlterarContatoDaPessoaCommand comando, PessoaAberta autorizada, CancellationToken cancellationToken)
    {
        PessoaDaPortaria pessoa = autorizada.Pessoa;
        Result<ContatoInformado> contato = ContatoInformado.Criar(comando.Telefone, comando.Email);
        FieldError[] recusas = pessoa.Retirada
            ? [new("pessoaId", PortariaErrors.PessoaRetirada()), .. contato.Errors]
            : [.. contato.Errors];

        return recusas.Length > 0
            ? Result.ValidationFailure(recusas)
            : await GravarAsync(comando, autorizada, contato.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> GravarAsync(
        AlterarContatoDaPessoaCommand comando, PessoaAberta autorizada, ContatoInformado contato,
        CancellationToken cancellationToken)
    {
        await contatos.GravarAsync(
            ContatoDaPessoaNoProcesso.Criar(comando.ProcessoId, autorizada.Pessoa.Pessoa, contato), cancellationToken)
            .ConfigureAwait(false);
        return await gravacao
            .ConfirmarAsync(comando.ProcessoId, autorizada, static _ => Task.FromResult(Result.Success()), cancellationToken)
            .ConfigureAwait(false);
    }
}
