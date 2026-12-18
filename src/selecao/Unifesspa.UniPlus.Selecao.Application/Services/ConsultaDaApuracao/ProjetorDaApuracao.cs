namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ProjetorDaApuracao(ProjetorDeItens projetor, IPortaDePermissaoPorPar porta, IVerificadorDeAcesso verificador)
{
    private static PermissionRequirement PermissaoDaBancaNaApuracao => PermissaoSelecao.LotesDoRetornoDoInepConsultar.Requisito;

    internal Task<DecisoesDaProjecao> DecidirAsync(Guid processoId, Guid unidadeId, CancellationToken cancellationToken) =>
        projetor.DecidirAsync(porta, AcessoAoProcesso.ResourceDaInscricao(unidadeId, processoId, null),
            ProtecaoDeclaradaNoDto.Pares<ApuracaoDaInscricaoDto>(), cancellationToken);

    internal static bool NumeroConsultavel(DecisoesDaProjecao decisoes) =>
        decisoes.PermitePropriedade<ApuracaoDaInscricaoDto>(nameof(ApuracaoDaInscricaoDto.NumeroInscricao));

    internal async Task RegistrarAsync(Guid processoId, AtoAutorizadoDaBanca ato, IReadOnlyList<LinhaApurada> linhas, CancellationToken cancellationToken)
    {
        if (linhas.Count == 0) return;
        PermissionRequirement requisito = PermissaoDaBancaNaApuracao;
        ResourceContext banca = ato.Recurso(processoId, requisito.Sensibilidade).Value!;
        DecisaoDeAcesso decisao = await verificador.AvaliarAsync(requisito, banca, cancellationToken).ConfigureAwait(false);
        if (decisao is DecisaoPermitida permitida)
            await verificador.RegistrarParaCadaAsync(permitida, ResourceTiposSelecao.Inscricao,
                [.. linhas.Select(static linha => linha.InscricaoId)], resourceEhInscricao: true, cancellationToken).ConfigureAwait(false);
    }
}
