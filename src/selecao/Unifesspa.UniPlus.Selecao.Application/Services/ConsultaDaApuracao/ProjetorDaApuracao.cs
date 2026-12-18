namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ProjetorDaApuracao(ProjetorDeItens projetor, IPortaDePermissaoPorPar porta, IVerificadorDeAcesso verificador)
{
    internal Task<DecisoesDaProjecao> DecidirAsync(Guid processoId, Guid unidadeId, CancellationToken cancellationToken) =>
        projetor.DecidirAsync(porta, AcessoAoProcesso.ResourceDaInscricao(unidadeId, processoId, null),
            ProtecaoDeclaradaNoDto.Pares<ApuracaoDaInscricaoDto>()
                .Concat(ProtecaoDeclaradaNoDto.Pares<IdentificadorDaInscricaoDto>()), cancellationToken);

    internal static bool NumeroConsultavel(DecisoesDaProjecao decisoes) =>
        decisoes.PermitePropriedade<ApuracaoDaInscricaoDto>(nameof(ApuracaoDaInscricaoDto.NumeroInscricao));

    internal async Task RegistrarAsync(DecisoesDaProjecao decisoes, IReadOnlyList<LinhaApurada> linhas, CancellationToken cancellationToken)
    {
        DecisaoPermitida? permitida = decisoes.DecisaoDo(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Interno);
        Guid[] inscricoes = [.. linhas.Where(static linha => linha.NumeroDaInscricao is not null).Select(static linha => linha.InscricaoId)];
        if (permitida is not null && inscricoes.Length > 0)
            await verificador.RegistrarParaCadaAsync(permitida, ResourceTiposSelecao.Inscricao,
                inscricoes, resourceEhInscricao: true, cancellationToken).ConfigureAwait(false);
    }
}
