namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

/// <summary>A pessoa a incluir na portaria, pelo CPF, com o contato dela e o termo assinado enviado.</summary>
/// <param name="Termo">Dispensado quando a pessoa já tem termo verificado que serve à portaria.</param>
public sealed record IncluirPessoaNaPortariaRequest(string? Cpf, string? Telefone, string? Email, TermoEnviadoRequest? Termo)
{
    public PedidoDeInclusaoNaPortaria ParaPedido() =>
        new(Cpf, Telefone, Email, Termo is null ? null : new TermoEnviadoNaInclusao(Termo.Id, Termo.ETag));

    public override string ToString() => nameof(IncluirPessoaNaPortariaRequest);
}

/// <param name="Id">O termo aberto para envio nesta portaria.</param>
/// <param name="ETag">O <c>ETag</c> que o armazenamento devolveu no envio do arquivo.</param>
public sealed record TermoEnviadoRequest(Guid Id, string? ETag);
