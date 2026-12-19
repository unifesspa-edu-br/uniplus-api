namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ProjetorDaApuracao(ProjetorDeItens projetor, IVerificadorDeAcesso verificador)
{
    internal async Task<DecisoesDaProjecao> DecidirAsync(Guid processoId, AtoAutorizadoDaBanca ato, CancellationToken cancellationToken)
    {
        PermissionRequirement permissao = PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao.Requisito;
        Result<ResourceContext> recurso = ato.Recurso(processoId, permissao.Sensibilidade);
        if (recurso.IsFailure) return DecisoesDaProjecao.Vazia;
        return await projetor.DecidirAsync(new PortaDoNumeroNaApuracao(), recurso.Value!,
            ProtecaoDeclaradaNoDto.Pares<ApuracaoDaInscricaoDto>()
                .Concat(ProtecaoDeclaradaNoDto.Pares<IdentificadorDaInscricaoDto>()), cancellationToken).ConfigureAwait(false);
    }

    internal async Task RegistrarAsync(DecisoesDaProjecao decisoes, IReadOnlyList<LinhaApurada> linhas, CancellationToken cancellationToken)
    {
        DecisaoPermitida? permitida = decisoes.DecisaoDo(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Interno);
        Guid[] inscricoes = [.. linhas.Where(static linha => linha.NumeroDaInscricao is not null).Select(static linha => linha.InscricaoId)];
        if (permitida is not null && inscricoes.Length > 0)
            await verificador.RegistrarParaCadaAsync(permitida, ResourceTiposSelecao.Inscricao,
                inscricoes, resourceEhInscricao: true, cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class PortaDoNumeroNaApuracao : IPortaDePermissaoPorPar
{
    public PermissionRequirement? Requisito(NaturezaDoItem natureza, ClassificacaoDeProtecao classificacao) =>
        natureza == NaturezaDoItem.Dado && classificacao == ClassificacaoDeProtecao.Interno
            ? PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao.Requisito : null;
}
