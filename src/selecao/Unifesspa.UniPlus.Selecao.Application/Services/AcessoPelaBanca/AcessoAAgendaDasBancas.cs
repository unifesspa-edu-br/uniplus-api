namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>O acesso já decidido à agenda de uma banca: o ato e a permissão que o abriu, a mesma que vai ao registro de acesso.</summary>
/// <param name="Ato">A banca, na versão da configuração em que o acesso foi decidido.</param>
/// <param name="Decisao">A decisão que permitiu o acesso.</param>
/// <remarks>As permissões são conferidas nesta ordem: conduzir, agendar e consultar. A primeira que permite é a do acesso. Quem entrou só para marcar
/// passa ainda por outra conferência, cuja decisão vai ao registro de cada inscrição exibida.</remarks>
public sealed record AcessoAAgendaDasBancas(AtoAutorizadoDaBanca Ato, DecisaoPermitida Decisao)
{
    /// <summary>A decisão que deixa ler quem está na banca, a que vai ao registro de cada inscrição exibida.</summary>
    public DecisaoPermitida DecisaoDaLeitura { get; init; } = Decisao;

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

    /// <summary>
    /// O que ainda precisa ser permitido, na ordem em que é conferido, a quem entrou só para marcar: estar designado à banca ou indicar a banca
    /// das pessoas convocadas, porque organizar a agenda pela unidade, sozinho, não mostra quem está nela. Vazio para quem já entrou como banca.
    /// </summary>
    public IEnumerable<(PermissionRequirement Permissao, Result<ResourceContext> Recurso)> ParaLerQuemEstaNaBanca(Guid processoId) =>
        ComoBanca ? [] : DesignadaOuIndica(Ato, processoId);

    /// <summary>As duas permissões, na ordem em que são conferidas, de que uma basta junto com a de marcar pela unidade.</summary>
    internal static IReadOnlyList<(PermissionRequirement Permissao, Result<ResourceContext> Recurso)> DesignadaOuIndica(
        AtoAutorizadoDaBanca ato, Guid processoId) =>
        [
            (PermissaoSelecao.SessoesDaBancaConsultar.Requisito,
                ato.Recurso(processoId, PermissaoSelecao.SessoesDaBancaConsultar.Requisito.Sensibilidade)),
            (PermissaoSelecao.BancasIndicar.Requisito,
                Result<ResourceContext>.Success(AcessoAoProcesso.ResourceDaIndicacaoDeBanca(ato.Fase, processoId))),
        ];

    /// <summary>A permissão que depende da designação na banca e sustenta o acesso, conferida de novo ao gravar; nula quando nenhuma depende dela.</summary>
    internal PermissionRequirement? PermissaoPelaDesignacao =>
        PelaConducao || DadoPor(PermissaoSelecao.SessoesDaBancaRegistrarPresenca) ? Decisao.Requisito
        : string.Equals(DecisaoDaLeitura.Requisito.Permissao, PermissaoSelecao.SessoesDaBancaConsultar.Codigo, StringComparison.Ordinal)
            ? DecisaoDaLeitura.Requisito
            : null;

    private bool DadoPor(PermissaoSelecao permissao) => string.Equals(Decisao.Requisito.Permissao, permissao.Codigo, StringComparison.Ordinal);
}
