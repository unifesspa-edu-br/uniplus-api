namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Quem atua em cada banca do processo, em memória; anota no roteiro do teste cada leitura, na ordem em que acontece.</summary>
internal sealed class AtuacoesNasBancasEmMemoria(List<string> roteiro) : IAtuacoesDaPessoaNasBancas
{
    private static readonly PessoaDaBanca Pessoa = new("emissor", "conta-de-quem-avalia");

    private readonly List<AtuacaoDeTitularEmBanca> _atuacoes = [];

    /// <summary>Põe a mesma pessoa em cada uma das bancas dadas, a partir do instante.</summary>
    internal void PorAMesmaPessoa(DateTimeOffset inicio, params Guid[] bancas) =>
        _atuacoes.AddRange(bancas.Select(banca => new AtuacaoDeTitularEmBanca(Pessoa, new(banca, inicio, null))));

    public Task<IReadOnlyList<AtuacaoDeTitularEmBanca>> ObterNaBancaAsync(Guid processoId, Guid bancaId, CancellationToken cancellationToken)
    {
        roteiro.Add("lê quem atua na banca");
        return Task.FromResult<IReadOnlyList<AtuacaoDeTitularEmBanca>>([.. _atuacoes.Where(atuacao => atuacao.Atuacao.BancaId == bancaId)]);
    }

    public Task<IReadOnlyList<AtuacaoDeTitularEmBanca>> ObterTitularesEmOutrasBancasAsync(
        Guid processoId, Guid bancaAtualId, IReadOnlyCollection<PessoaDaBanca> pessoas, CancellationToken cancellationToken)
    {
        roteiro.Add("lê o que fazem nas outras");
        return Task.FromResult<IReadOnlyList<AtuacaoDeTitularEmBanca>>(
            [.. _atuacoes.Where(atuacao => atuacao.Atuacao.BancaId != bancaAtualId && pessoas.Any(atuacao.Pessoa.EhAMesmaPessoaQue))]);
    }

    public Task<IReadOnlyList<DesignacaoAtualDaPessoa>> ListarDesignacoesAtuaisAsync(
        Guid processoId, IReadOnlyCollection<PessoaDaBanca> pessoas, IReadOnlyCollection<Guid> bancas, DateTimeOffset instante, CancellationToken cancellationToken) =>
        throw new NotSupportedException("O cadastro das bancas não lê as designações por pessoa.");

    public Task<bool> ConstaEmDesignacaoDaPortariaAsync(Guid portariaId, PessoaDaBanca pessoa, CancellationToken cancellationToken) =>
        throw new NotSupportedException("O cadastro das bancas não retira pessoa de portaria.");

    public Task<IReadOnlyList<AtuacaoDaPessoaEmBanca>> ObterEmOutrasBancasAsync(
        Guid processoId, Guid bancaAtualId, PessoaDaBanca pessoa, PeriodoDaSubstituicao periodo, CancellationToken cancellationToken) =>
        throw new NotSupportedException("O cadastro das bancas não registra substituição.");
}
