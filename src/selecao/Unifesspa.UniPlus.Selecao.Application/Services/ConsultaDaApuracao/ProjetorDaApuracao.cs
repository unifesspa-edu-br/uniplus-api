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

public sealed class ProjetorDaApuracao(ProjetorDeItens projetor, AcessoAsInscricoesExibidas acesso)
{
    internal async Task<Result<DecisaoPermitida>> DecidirAsync(Guid processoId, AtoAutorizadoDaBanca ato, CancellationToken cancellationToken)
    {
        PermissionRequirement permissao = PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao.Requisito;
        Result<ResourceContext> recurso = ato.Recurso(processoId, permissao.Sensibilidade);
        if (recurso.IsFailure) return Result<DecisaoPermitida>.Failure(AcessoAoProcesso.NaoEncontrado());
        DecisoesDaProjecao decisoes = await projetor.DecidirAsync(new PortaDoNumeroNaApuracao(permissao), recurso.Value!,
            ProtecaoDeclaradaNoDto.Pares<ApuracaoDaInscricaoDto>()
                .Concat(ProtecaoDeclaradaNoDto.Pares<IdentificadorDaInscricaoDto>()), cancellationToken).ConfigureAwait(false);
        return await acesso.DecidirAsync(decisoes.DecisaoDo(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Interno),
            permissao, recurso.Value!, cancellationToken).ConfigureAwait(false);
    }

    internal Task RegistrarAsync(DecisaoPermitida exercida, IReadOnlyList<LinhaApurada> linhas, CancellationToken cancellationToken) =>
        acesso.RegistrarAsync(exercida, linhas.Select(static linha => linha.InscricaoId), cancellationToken);
}

/// <summary>Libera só o número da inscrição, por uma permissão da banca, sem abrir os outros dados da mesma classificação.</summary>
internal sealed class PortaDoNumeroNaApuracao(PermissionRequirement permissao) : IPortaDePermissaoPorPar
{
    public PermissionRequirement? Requisito(NaturezaDoItem natureza, ClassificacaoDeProtecao classificacao) =>
        natureza == NaturezaDoItem.Dado && classificacao == ClassificacaoDeProtecao.Interno
            ? permissao : null;
}
