namespace Unifesspa.UniPlus.Selecao.Application.Queries.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.ContasPorCpf;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Procura a conta pelo CPF para a inclusão na portaria, na ordem em que cada passo depende do anterior: permissão, CPF do
/// corpo, limite, busca registrada. Conta sem e-mail institucional é recusada, e o e-mail não sai na resposta.
/// </summary>
public sealed class ConsultarContaParaPortariaQueryHandler(
    AcessoDaConsultaPorPortaria acesso,
    BuscaDeContaRegistrada busca,
    TermoAproveitavel aproveitavel,
    IPortariaDeDesignacaoRepository portarias,
    IDominiosInstitucionais dominios)
{
    public async Task<Result<ContaParaPortariaDto>> Handle(ConsultarContaParaPortariaQuery consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        Result<PortariaConsultada> portaria = await acesso.DecidirAsync(consulta.ProcessoId, consulta.PortariaId, cancellationToken)
            .ConfigureAwait(false);
        if (portaria.IsFailure)
        {
            return Result<ContaParaPortariaDto>.Failure(portaria.Error!);
        }

        Result<Cpf> cpf = await busca.LerCpfAsync(portaria.Value!.Decisao.Registro, consulta.LeitorDoCorpo, cancellationToken)
            .ConfigureAwait(false);

        return cpf.IsFailure
            ? Result<ContaParaPortariaDto>.ValidationFailure(cpf.Errors)
            : await BuscarAsync(portaria.Value, cpf.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ContaParaPortariaDto>> BuscarAsync(PortariaConsultada portaria, Cpf cpf, CancellationToken cancellationToken)
    {
        Result<ContaEncontrada> conta = await busca
            .BuscarAsync(portaria.Decisao.Registro, cpf, cancellationToken, encontrada => EmailDaConta.EhInstitucional(encontrada, dominios))
            .ConfigureAwait(false);

        return conta.IsFailure
            ? Result<ContaParaPortariaDto>.ValidationFailure(conta.Errors)
            : await ResponderAsync(portaria, conta.Value!, cpf, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ContaParaPortariaDto>> ResponderAsync(
        PortariaConsultada portaria, ContaEncontrada conta, Cpf cpf, CancellationToken cancellationToken)
    {
        PessoaDaBanca pessoa = new(conta.Emissor, conta.ContaId);
        IReadOnlyList<PortariaDeDesignacao> daPessoa = await portarias
            .ListarDaPessoaAsync(portaria.Portaria.ProcessoSeletivoId, pessoa, cancellationToken).ConfigureAwait(false);
        bool consta = daPessoa.Any(p => p.Id == portaria.Portaria.Id && p.Pessoas.Any(x => !x.Retirada));
        bool aproveitado = await aproveitavel.DaPessoaAsync(portaria.Portaria, pessoa, portaria.Analises, cancellationToken)
            .ConfigureAwait(false) is not null;

        return Result<ContaParaPortariaDto>.Success(new(conta.NomeParaExibicao, cpf.Valor, consta, aproveitado));
    }
}
