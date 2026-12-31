namespace Unifesspa.UniPlus.Selecao.Application.Services.Portarias;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

/// <summary>
/// A pessoa escolhida para a banca. Vem com a portaria sempre que existe, mesmo recusada, para as regras da composição a
/// conferirem junto e todas as recusas saírem de uma vez.
/// </summary>
internal sealed record Escolha(PortariaDeDesignacao? Portaria, PessoaDaPortaria? Pessoa, IReadOnlyList<FieldError> Recusas);

/// <summary>Confere quem a unidade escolhe para a banca: consta na portaria, ela cobre a análise e o termo está verificado.</summary>
public sealed class EscolhaNaPortaria(IPortariaDeDesignacaoRepository portarias, ITermoAssinadoDaBancaRepository termos)
{
    internal const string Campo = "pessoaDaPortariaId";

    internal async Task<Escolha> EscolherAsync(
        Guid processoId, Guid? pessoaId, Guid? analiseId, CancellationToken cancellationToken)
    {
        if (pessoaId is not Guid id)
        {
            return SemPessoa(PortariaErrors.PessoaNaoEscolhida());
        }

        // A portaria fica travada em leitura até o fim: a retirada da pessoa espera a escolha, e vice-versa.
        PortariaDeDesignacao? portaria = await portarias.ObterParaEscolhaAsync(processoId, id, cancellationToken).ConfigureAwait(false);
        PessoaDaPortaria? pessoa = portaria?.Pessoas.FirstOrDefault(p => p.Id == pessoaId);
        return pessoa is null
            ? SemPessoa(PortariaErrors.PessoaNaoEncontrada())
            : await ConferidaAsync(portaria!, pessoa, analiseId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Escolha> ConferidaAsync(
        PortariaDeDesignacao portaria, PessoaDaPortaria pessoa, Guid? analiseId, CancellationToken cancellationToken)
    {
        TermoAssinadoDaBanca? termo = await TermoAsync(pessoa, cancellationToken).ConfigureAwait(false);
        Result<PessoaDaPortaria> conferida = portaria.ConferirEscolha(pessoa.Id, analiseId, termo);

        return new(portaria, pessoa, conferida.IsSuccess ? [] : conferida.Errors);
    }

    private static Escolha SemPessoa(DomainError recusa) => new(null, null, [new(Campo, recusa)]);

    /// <summary>A designação que passa a atuar precisa do termo verificado na portaria dela.</summary>
    internal async Task<IReadOnlyList<FieldError>> ConferirTermoAsync(
        Guid processoId, DesignacaoNaBanca designacao, string campo, CancellationToken cancellationToken)
    {
        PortariaDeDesignacao? portaria = designacao.PortariaId is Guid id
            ? await portarias.ObterAsync(processoId, id, cancellationToken).ConfigureAwait(false)
            : null;
        PessoaDaPortaria? pessoa = portaria?.Pessoas.FirstOrDefault(p => p.Pessoa.EhAMesmaPessoaQue(designacao.Pessoa));
        TermoAssinadoDaBanca? termo = pessoa is null ? null : await TermoAsync(pessoa, cancellationToken).ConfigureAwait(false);
        DomainError? recusa = portaria is null
            ? PortariaErrors.TermoAusente()
            : portaria.RecusaDoTermoDe(designacao.Pessoa, termo);

        return recusa is null ? [] : [new(campo, recusa)];
    }

    private async Task<TermoAssinadoDaBanca?> TermoAsync(PessoaDaPortaria pessoa, CancellationToken cancellationToken) =>
        pessoa.TermoId is Guid id ? await termos.ObterAsync(id, cancellationToken).ConfigureAwait(false) : null;
}
