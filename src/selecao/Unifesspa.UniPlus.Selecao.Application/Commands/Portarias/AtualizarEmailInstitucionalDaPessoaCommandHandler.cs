namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.ContasPorCpf;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AtualizarEmailInstitucionalDaPessoaCommandHandler(
    AcessoAsPortarias acesso, AcessoDaConsultaPorPortaria acessoDaConsulta, BuscaDaPessoaAIncluir busca,
    GravacaoDoContatoDaPessoa gravacao, IContatoDaPessoaNoProcessoRepository contatos, BancasDasPessoasDaPortaria bancas)
{
    public async Task<(Result Resposta, IEnumerable<object> Mensagens)> Handle(AtualizarEmailInstitucionalDaPessoaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<PessoaAberta> aberta = await acesso.AbrirPessoaAsync(comando.ProcessoId, comando.PortariaId, comando.PessoaId, cancellationToken).ConfigureAwait(false);
        if (aberta.IsFailure) return (Result.Failure(aberta.Error!), []);
        Result resultado = await AvaliarAsync(comando, aberta.Value!, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure) return (resultado, []);
        return (resultado, await PedirConvitesAsync(comando.ProcessoId, aberta.Value!, cancellationToken).ConfigureAwait(false));
    }

    private async Task<IEnumerable<object>> PedirConvitesAsync(Guid processoId, PessoaAberta aberta, CancellationToken cancellationToken)
    {
        PessoaDaBanca pessoa = aberta.Pessoa.Pessoa;
        ILookup<(string, string), BancaDaPessoaDto> lidas = await bancas.ListarAsync(
            processoId, [pessoa], aberta.Analises, cancellationToken).ConfigureAwait(false);
        Guid[] ids = [.. lidas[(pessoa.Emissor, pessoa.ContaId)].Select(static banca => banca.BancaId).Distinct()];
        return ids.Length == 0 ? [] : [new RefazerConvitesDasBancas(processoId, ids)];
    }

    private async Task<Result> AvaliarAsync(AtualizarEmailInstitucionalDaPessoaCommand comando, PessoaAberta aberta, CancellationToken cancellationToken)
    {
        Result<DecisaoPermitida> decisao = await acessoDaConsulta.DecidirParaPessoaAsync(comando.ProcessoId, aberta, cancellationToken).ConfigureAwait(false);
        return decisao.IsFailure ? Result.Failure(decisao.Error!) : await ConferirAsync(comando, aberta, decisao.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> ConferirAsync(AtualizarEmailInstitucionalDaPessoaCommand comando, PessoaAberta aberta, DecisaoPermitida decisao, CancellationToken cancellationToken)
    {
        Result<Cpf> cpf = Cpf.Criar(comando.Cpf);
        List<FieldError> recusas = await RecusasDaPessoaAsync(comando.ProcessoId, aberta, cancellationToken).ConfigureAwait(false);
        if (cpf.IsFailure) recusas.Add(new("cpf", cpf.Error!));
        if (aberta.Pessoa.Retirada || cpf.IsFailure)
        {
            await busca.RegistrarNaoExecutadaAsync(decisao, cancellationToken).ConfigureAwait(false);
            return Result.ValidationFailure(recusas);
        }

        Result<ContaProcurada> conta = await busca.ProcurarContaAsync(decisao, cpf.Value!, cancellationToken).ConfigureAwait(false);
        if (conta.IsFailure) return Result.ValidationFailure(conta.Errors);
        recusas.AddRange(RecusasDaConta(aberta, conta.Value!));
        if (recusas.Count > 0) return Result.ValidationFailure(recusas);
        return await GravarAsync(comando.ProcessoId, aberta, conta.Value!.Conta!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<List<FieldError>> RecusasDaPessoaAsync(Guid processoId, PessoaAberta aberta, CancellationToken cancellationToken)
    {
        if (aberta.Pessoa.Retirada) return [new("pessoaId", PortariaErrors.PessoaRetirada())];
        bool existe = await contatos.ExisteAsync(processoId, aberta.Pessoa.Pessoa, cancellationToken).ConfigureAwait(false);
        return existe ? [] : [new("pessoaId", PortariaErrors.PessoaSemContato())];
    }

    private async Task<Result> GravarAsync(Guid processoId, PessoaAberta aberta, ContaEncontrada conta, CancellationToken cancellationToken)
    {
        Email email = Email.Criar(conta.Email).Value!;
        return await gravacao.ConfirmarAsync(processoId, aberta,
            async ct => await contatos.GravarEmailInstitucionalAsync(processoId, aberta.Pessoa.Pessoa, email, ct).ConfigureAwait(false)
                ? Result.Success() : Result.ValidationFailure([new FieldError("pessoaId", PortariaErrors.PessoaSemContato())]), cancellationToken).ConfigureAwait(false);
    }

    private static List<FieldError> RecusasDaConta(PessoaAberta aberta, ContaProcurada procurada)
    {
        if (procurada.Conta is not { } conta) return [new("cpf", PortariaErrors.PessoaSemConta())];
        List<FieldError> recusas = [];
        if (!string.Equals(conta.Emissor, aberta.Pessoa.Pessoa.Emissor, StringComparison.Ordinal) ||
            !string.Equals(conta.ContaId, aberta.Pessoa.Pessoa.ContaId, StringComparison.Ordinal))
            recusas.Add(new("cpf", PortariaErrors.ContaDiferenteDaPessoa()));
        if (procurada.Recusa is { } recusa) recusas.Add(new("cpf", recusa));
        return recusas;
    }
}
