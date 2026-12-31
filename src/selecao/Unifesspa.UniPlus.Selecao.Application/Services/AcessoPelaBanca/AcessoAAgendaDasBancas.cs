namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>O acesso já decidido à agenda de uma banca: o ato e a permissão que o abriu, a mesma que vai ao registro de acesso.</summary>
/// <param name="Ato">A banca, na versão da configuração em que o acesso foi decidido.</param>
/// <param name="Decisao">A decisão que permitiu o acesso.</param>
/// <remarks>As permissões são conferidas nesta ordem: conduzir, agendar e consultar. A primeira que permite é a do acesso.</remarks>
public sealed record AcessoAAgendaDasBancas(AtoAutorizadoDaBanca Ato, DecisaoPermitida Decisao)
{
    /// <summary>A decisão que permite ler dados sensíveis na agenda, quando houver.</summary>
    public DecisaoPermitida? DecisaoDosDadosSensiveis { get; init; }

    /// <summary>A decisão registrada para as inscrições exibidas.</summary>
    public DecisaoPermitida DecisaoParaRegistro => DecisaoDosDadosSensiveis ?? Decisao;

    /// <summary>Se a agenda pode mostrar modalidade e deficiências.</summary>
    public bool PodeVerDadosSensiveis => PelaConducao || DecisaoDosDadosSensiveis is not null;

    /// <summary>Decide a permissão sensível na unidade da banca, sem registrar a negativa de projeção.</summary>
    public Task<DecisaoDeAcesso?> DecidirDadosSensiveisAsync(IVerificadorDeAcesso verificador, Guid processoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);
        return PodeAgendar && !PelaConducao
            ? AvaliarDadosSensiveisAsync(verificador, processoId, cancellationToken) : Task.FromResult<DecisaoDeAcesso?>(null);
    }

    private async Task<DecisaoDeAcesso?> AvaliarDadosSensiveisAsync(IVerificadorDeAcesso verificador, Guid processoId, CancellationToken cancellationToken) =>
        await verificador.AvaliarAsync(PermissaoSelecao.DadosSensiveisConsultar.Requisito,
            AcessoAoProcesso.ResourceDaInscricao(Ato.Fase.UnidadeId, processoId, null)
                .ComSensibilidade(PermissaoSelecao.DadosSensiveisConsultar.Requisito.Sensibilidade), cancellationToken).ConfigureAwait(false);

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
