namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>O acesso à agenda da banca que o filtro <see cref="ExigeAgendaDasBancasAttribute"/> permitiu, guardado na requisição.</summary>
internal static class AcessoAAgendaNaRequisicao
{
    private const string Chave = "Unifesspa.UniPlus.Selecao.AcessoAAgendaDasBancas";

    internal static void Guardar(HttpContext contexto, AcessoAAgendaDasBancas acesso) => contexto.Items[Chave] = acesso;

    /// <summary>O acesso permitido; só existe depois de o filtro permitir a requisição.</summary>
    internal static AcessoAAgendaDasBancas Acesso(HttpContext contexto) =>
        contexto.Items.TryGetValue(Chave, out object? guardado) && guardado is AcessoAAgendaDasBancas acesso
            ? acesso
            : throw new InvalidOperationException("A ação exige o filtro que autoriza a agenda da banca, e ele não deixou o acesso na requisição.");
}
