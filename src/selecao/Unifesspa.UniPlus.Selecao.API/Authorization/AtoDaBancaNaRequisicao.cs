namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>O ato da banca que o filtro <see cref="ExigeAtoDaBancaAttribute"/> autorizou, guardado na requisição.</summary>
internal static class AtoDaBancaNaRequisicao
{
    internal const string Chave = "Unifesspa.UniPlus.Selecao.AtoAutorizadoDaBanca";

    /// <summary>A versão da configuração em que o acesso foi decidido; só existe depois de o filtro permitir a requisição.</summary>
    internal static Guid VersaoConfiguracaoAutorizada(HttpContext contexto) => Ato(contexto).VersaoConfiguracaoId;

    /// <summary>O ato em que o acesso foi decidido; só existe depois de o filtro permitir a requisição.</summary>
    internal static AtoAutorizadoDaBanca Ato(HttpContext contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        return contexto.Items.TryGetValue(Chave, out object? guardado) && guardado is AtoAutorizadoDaBanca ato
            ? ato
            : throw new InvalidOperationException("A ação exige o filtro que autoriza o ato da banca, e ele não deixou o ato na requisição.");
    }
}
