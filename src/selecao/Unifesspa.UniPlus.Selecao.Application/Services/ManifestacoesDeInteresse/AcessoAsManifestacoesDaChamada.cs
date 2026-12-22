namespace Unifesspa.UniPlus.Selecao.Application.Services.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Decide que campos da lista a pessoa vê, pela permissão de cada classe de dado na unidade da fase, e registra o acesso a
/// cada inscrição exibida.
/// </summary>
public sealed class AcessoAsManifestacoesDaChamada(
    ProjetorDeItens projetor, IVerificadorDeAcesso verificador, IPortaDePermissaoPorPar porta)
{
    // Da classe mais alta para a mais baixa: o registro leva a mais alta que a pessoa exerceu.
    private static readonly (NaturezaDoItem Natureza, ClassificacaoDeProtecao Classificacao)[] Classes =
        [.. ProtecaoDeclaradaNoDto.Pares<ManifestacaoDaChamadaDto>()
            .Select(static par => (par.Natureza, par.Classificacao)).Distinct().OrderByDescending(static par => par.Classificacao)];

    internal Task<DecisoesDaProjecao> DecidirAsync(ResourceContext inscricoesDoProcesso, CancellationToken cancellationToken) =>
        projetor.DecidirAsync(porta, inscricoesDoProcesso, Classes, cancellationToken);

    /// <summary>
    /// Registra um acesso por inscrição da página. Sem permissão de classe alguma, a linha traz só o identificador da
    /// confirmação, e o registro leva a permissão de consultar as manifestações.
    /// </summary>
    internal async Task RegistrarAsync(DecisoesDaProjecao decisoes, ResourceContext inscricoesDoProcesso,
        IReadOnlyList<ManifestacaoDeInteresseRecebida> pagina, CancellationToken cancellationToken)
    {
        if (pagina.Count == 0)
        {
            return;
        }

        DecisaoDeAcesso exercida = Classes.Select(par => decisoes.DecisaoDo(par.Natureza, par.Classificacao)).FirstOrDefault(static d => d is not null)
            ?? await verificador.AvaliarAsync(PermissaoSelecao.ManifestacoesDeInteresseConsultar.Requisito, inscricoesDoProcesso, cancellationToken)
                .ConfigureAwait(false);
        if (exercida is DecisaoPermitida permitida)
        {
            await verificador.RegistrarParaCadaAsync(permitida, ResourceTiposSelecao.Inscricao,
                [.. pagina.Select(static m => m.InscricaoId)], resourceEhInscricao: true, cancellationToken).ConfigureAwait(false);
        }
    }
}
