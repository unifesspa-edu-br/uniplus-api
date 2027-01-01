namespace Unifesspa.UniPlus.Selecao.Application.Services.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;
using Unifesspa.UniPlus.Selecao.Application.Services.ContasPorCpf;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Confere o que o pedido de inclusão traz e procura a conta pelo CPF, antes de qualquer trava no banco. O servidor refaz a
/// busca: nome e conta vindos de quem pede não são aceitos.
/// </summary>
public sealed class BuscaDaPessoaAIncluir(
    BuscaDeContaRegistrada busca, IRegistroDaConsultaDeConta registro, IDominiosInstitucionais dominios)
{
    internal async Task<Result<PessoaProcurada>> ProcurarAsync(
        DecisaoPermitida decisao, PedidoDeInclusaoNaPortaria pedido, CancellationToken cancellationToken)
    {
        Result<Cpf> cpf = Cpf.Criar(pedido.Cpf);
        Result<ContatoInformado> contato = ContatoInformado.Criar(pedido.Telefone, pedido.Email);
        if (cpf.IsFailure)
        {
            await RegistrarNaoExecutadaAsync(decisao, cancellationToken).ConfigureAwait(false);
            return Result<PessoaProcurada>.Success(new(false, null, Contato(contato), null, [new("cpf", cpf.Error!), .. contato.Errors]));
        }

        return await ProcurarContaAsync(decisao, cpf.Value!, contato, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<PessoaProcurada>> ProcurarContaAsync(
        DecisaoPermitida decisao, Cpf cpf, Result<ContatoInformado> contato, CancellationToken cancellationToken)
    {
        Result<ContaProcurada> procurada = await ProcurarContaAsync(decisao, cpf, cancellationToken).ConfigureAwait(false);
        if (procurada.IsFailure)
        {
            return Result<PessoaProcurada>.ValidationFailure(procurada.Errors);
        }

        ContaEncontrada? conta = procurada.Value!.Conta;
        PessoaDaBanca? pessoa = conta is { } achada ? new(achada.Emissor, achada.ContaId, achada.NomeParaExibicao) : null;
        DomainError? recusa = conta is null ? PortariaErrors.PessoaSemConta() : procurada.Value.Recusa;
        FieldError[] daConta = recusa is null ? [] : [new("cpf", recusa)];

        Email? email = conta is { Email: { } endereco } && recusa is null ? Email.Criar(endereco).Value : null;
        return Result<PessoaProcurada>.Success(new(true, pessoa, Contato(contato), email, [.. contato.Errors, .. daConta]));
    }

    private static ContatoInformado? Contato(Result<ContatoInformado> contato) => contato.IsSuccess ? contato.Value : null;

    internal Task<Result<ContaProcurada>> ProcurarContaAsync(DecisaoPermitida decisao, Cpf cpf, CancellationToken cancellationToken) =>
        busca.ProcurarAsync(decisao.Registro, cpf,
            conta => EmailDaConta.EhInstitucional(conta, dominios) && Email.Criar(conta.Email).IsSuccess, cancellationToken);

    internal Task RegistrarNaoExecutadaAsync(DecisaoPermitida decisao, CancellationToken cancellationToken) =>
        registro.RegistrarFinalAsync(decisao.Registro, SituacaoDaBuscaDeConta.BuscaNaoExecutada, null, cancellationToken);
}

internal sealed record PessoaProcurada(
    bool CpfValido, PessoaDaBanca? Pessoa, ContatoInformado? Contato, Email? EmailInstitucional, IReadOnlyList<FieldError> Recusas)
{
    public override string ToString() => nameof(PessoaProcurada);
}
