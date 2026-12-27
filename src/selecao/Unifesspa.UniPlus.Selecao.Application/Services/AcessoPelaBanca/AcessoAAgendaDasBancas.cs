namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>O acesso já decidido à agenda de uma banca: o ato e a permissão que o abriu, a mesma que vai ao registro de acesso.</summary>
/// <param name="Ato">A banca, na versão da configuração em que o acesso foi decidido.</param>
/// <param name="Decisao">A decisão que permitiu o acesso.</param>
/// <remarks>As permissões são conferidas nesta ordem: conduzir, agendar e consultar. A primeira que permite é a do acesso.</remarks>
public sealed record AcessoAAgendaDasBancas(AtoAutorizadoDaBanca Ato, DecisaoPermitida Decisao)
{
    /// <summary>As permissões que deixam marcar e alterar as sessões, na ordem em que são conferidas.</summary>
    internal static IReadOnlyList<PermissaoSelecao> PermissoesDeAgendar { get; } =
        [PermissaoSelecao.SessoesDaBancaConduzir, PermissaoSelecao.SessoesDaBancaAgendar];

    /// <summary>Se o acesso foi dado pela condução da banca.</summary>
    internal bool PelaConducao => DadoPor(PermissaoSelecao.SessoesDaBancaConduzir);

    /// <summary>Se quem tem o acesso marca e altera as sessões, por conduzir a banca ou pela unidade.</summary>
    internal bool PodeAgendar => PermissoesDeAgendar.Any(DadoPor);

    /// <summary>Se o acesso foi dado pela designação na banca, para conduzir, consultar ou registrar presença.</summary>
    internal bool ComoBanca => PelaConducao || DadoPor(PermissaoSelecao.SessoesDaBancaConsultar)
        || DadoPor(PermissaoSelecao.SessoesDaBancaRegistrarPresenca);

    private bool DadoPor(PermissaoSelecao permissao) => string.Equals(Decisao.Requisito.Permissao, permissao.Codigo, StringComparison.Ordinal);
}
