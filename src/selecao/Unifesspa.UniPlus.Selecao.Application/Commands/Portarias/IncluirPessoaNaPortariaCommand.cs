namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

public sealed record IncluirPessoaNaPortariaCommand(Guid ProcessoId, Guid PortariaId, PedidoDeInclusaoNaPortaria Pedido)
    : ICommand<Result<PessoaIncluidaDto>>;

/// <param name="Termo">O arquivo enviado; nulo quando a pessoa já tem termo verificado que serve à portaria.</param>
public sealed record PedidoDeInclusaoNaPortaria(string? Cpf, string? Telefone, string? Email, TermoEnviadoNaInclusao? Termo)
{
    public override string ToString() => nameof(PedidoDeInclusaoNaPortaria);
}

public sealed record TermoEnviadoNaInclusao(Guid Id, string? ETag);
