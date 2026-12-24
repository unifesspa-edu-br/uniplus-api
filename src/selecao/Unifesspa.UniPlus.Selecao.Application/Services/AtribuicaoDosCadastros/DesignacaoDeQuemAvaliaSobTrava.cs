namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Confere, com os bloqueios já tomados (<see cref="TravasDoCadastro"/>), que quem avalia ainda tem a permissão e a designação em
/// exercício na banca.
/// </summary>
public sealed class DesignacaoDeQuemAvaliaSobTrava(IVerificadorDeAcesso verificador, IDesignacoesDeQuemAvaliaRepository designacoes)
{
    /// <returns>A designação em exercício, ou nulo quando ela ou a permissão deixou de valer.</returns>
    internal async Task<DesignacaoNaBanca?> ConferirAsync(AtoAutorizadoDaBanca ato, Guid processoSeletivoId, PessoaDaBanca pessoa,
        DateTimeOffset instante, CancellationToken cancellationToken) =>
        await DesignacaoSobTrava.ConferirAsync(verificador, ato, processoSeletivoId,
            PermissaoSelecao.AvaliacoesAvaliar.Requisito, cancellationToken).ConfigureAwait(false)
            ? await designacoes.ObterEmExercicioAsync(ato.Vinculos.BancaId, pessoa, instante, cancellationToken).ConfigureAwait(false)
            : null;
}
