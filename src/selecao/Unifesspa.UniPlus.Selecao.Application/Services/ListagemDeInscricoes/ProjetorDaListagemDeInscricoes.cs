namespace Unifesspa.UniPlus.Selecao.Application.Services.ListagemDeInscricoes;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Decide e registra a visibilidade das inscrições listadas.</summary>
public sealed class ProjetorDaListagemDeInscricoes(
    ProjetorDeItens projetor, IPortaDePermissaoPorPar porta, IProcessoSeletivoRepository processos,
    IRegistroCodecsEnvelope codecs, AcessoAsInscricoesExibidas exibidas)
{
    public async Task<Result<ProjecaoDaListagemDeInscricoes>> DecidirAsync(
        Guid processoId, ResourceContext resource, PermissionRequirement permissaoDaConsulta, CancellationToken cancellationToken)
    {
        LeituraDasVersoes versoes = await VersoesDoProcessoNaListagem.LerAsync(processoId, processos, codecs, cancellationToken).ConfigureAwait(false);
        (NaturezaDoItem Natureza, ClassificacaoDeProtecao Classificacao)[] classes = ClassesPedidas(versoes);
        DecisoesDaProjecao decisoes = await projetor.DecidirAsync(porta, resource, classes, cancellationToken).ConfigureAwait(false);
        DecisaoPermitida? daClasse = classes.Select(par => decisoes.DecisaoDo(par.Natureza, par.Classificacao))
            .FirstOrDefault(static decisao => decisao is not null);
        Result<DecisaoPermitida> exercida = await exibidas.DecidirAsync(daClasse, permissaoDaConsulta, resource, cancellationToken).ConfigureAwait(false);
        return exercida.IsFailure
            ? Result<ProjecaoDaListagemDeInscricoes>.Failure(exercida.Error!)
            : Result<ProjecaoDaListagemDeInscricoes>.Success(new ProjecaoDaListagemDeInscricoes(decisoes, exercida.Value!, versoes));
    }

    public Task RegistrarCadaInscricaoAsync(ProjecaoDaListagemDeInscricoes projecao,
        IReadOnlyList<ResumoDaInscricaoDoProcesso> inscricoes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(projecao);
        return exibidas.RegistrarAsync(projecao.DecisaoExercida, inscricoes.Select(static i => i.Id), cancellationToken);
    }

    /// <summary>Ordena as classes da mais alta para a mais baixa, para registrar a decisão exercida pela linha.</summary>
    private static (NaturezaDoItem, ClassificacaoDeProtecao)[] ClassesPedidas(LeituraDasVersoes versoes) =>
        [.. ProtecaoDeclaradaNoDto.Pares<InscricaoDoProcessoDto>()
            .Select(static par => (par.Natureza, par.Classificacao))
            .Concat(versoes.NomeEntraNosPares ? [(NaturezaDoItem.Dado, versoes.ClassificacaoDoNome)] : [])
            .Distinct().OrderByDescending(static par => par.Item2)];
}
