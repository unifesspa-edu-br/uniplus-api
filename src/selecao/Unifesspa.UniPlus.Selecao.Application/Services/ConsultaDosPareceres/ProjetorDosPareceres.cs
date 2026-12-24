namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Decide, pela permissão de emitir o parecer e pela designação na banca, se a pessoa vê o número das inscrições e o texto do parecer nestas
/// consultas, e registra o acesso a cada inscrição mostrada.
/// </summary>
internal sealed class ProjetorDosPareceres(ProjetorDeItens projetor, AcessoAsInscricoesExibidas acesso)
{
    private static PermissionRequirement Permissao => PermissaoSelecao.InscricoesEmitirParecerDeClassificacao.Requisito;

    /// <returns>A recusa, já registrada, quando a pessoa não pode ver o número; então a consulta não mostra nada.</returns>
    internal Task<Result<DecisaoPermitida>> DecidirAsync(Guid processoId, AtoAutorizadoDaBanca ato, CancellationToken ct) =>
        DecidirAsync(new PortaDoNumeroNaApuracao(Permissao), ClassificacaoDeProtecao.Interno, processoId, ato,
            ProtecaoDeclaradaNoDto.Pares<InscricaoComParecerDto>().Concat(ProtecaoDeclaradaNoDto.Pares<IdentificadorDaInscricaoAvaliadaDto>()), ct);

    /// <returns>A recusa, já registrada, quando a pessoa não pode ler o texto do parecer.</returns>
    internal Task<Result<DecisaoPermitida>> DecidirReleituraAsync(Guid processoId, AtoAutorizadoDaBanca ato, CancellationToken ct) =>
        DecidirAsync(new PortaDaReleitura(), ClassificacaoDeProtecao.Sensivel, processoId, ato, ProtecaoDeclaradaNoDto.Pares<ParecerRelidoDto>(), ct);

    internal Task RegistrarAsync(DecisaoPermitida permitida, IReadOnlyList<LinhaDoParecer> linhas, CancellationToken ct) =>
        acesso.RegistrarAsync(permitida, linhas.Select(static linha => linha.InscricaoId), ct);

    private async Task<Result<DecisaoPermitida>> DecidirAsync(IPortaDePermissaoPorPar porta, ClassificacaoDeProtecao exibida, Guid processoId,
        AtoAutorizadoDaBanca ato, IEnumerable<(NaturezaDoItem Natureza, ClassificacaoDeProtecao Classificacao)> pares, CancellationToken ct)
    {
        Result<ResourceContext> recurso = ato.Recurso(processoId, Permissao.Sensibilidade);
        if (recurso.IsFailure) return Result<DecisaoPermitida>.Failure(AcessoAoProcesso.NaoEncontrado());
        DecisoesDaProjecao decisoes = await projetor.DecidirAsync(porta, recurso.Value!, pares, ct).ConfigureAwait(false);
        return await acesso.DecidirAsync(decisoes.DecisaoDo(NaturezaDoItem.Dado, exibida), Permissao, recurso.Value!, ct).ConfigureAwait(false);
    }

    /// <summary>Libera o número e o texto do parecer que a própria banca deu, os únicos dados protegidos da releitura.</summary>
    private sealed class PortaDaReleitura : IPortaDePermissaoPorPar
    {
        public PermissionRequirement? Requisito(NaturezaDoItem natureza, ClassificacaoDeProtecao classificacao) => (natureza, classificacao) switch
        {
            (NaturezaDoItem.Dado, ClassificacaoDeProtecao.Interno or ClassificacaoDeProtecao.Sensivel) => Permissao,
            _ => null,
        };
    }
}
