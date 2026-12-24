namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As definições guardadas em memória; anota no roteiro do teste cada operação, na ordem em que acontece.</summary>
internal sealed class FormasDeEncaminhamentoEmMemoria(List<string> roteiro) : IFormaDeEncaminhamentoRepository
{
    internal List<DefinicaoDaFormaDeEncaminhamento> Definicoes { get; } = [];

    public Task TravarAsync(Guid processoId, Guid primeiraBancaId, CancellationToken cancellationToken)
    {
        roteiro.Add("trava a banca");
        return Task.CompletedTask;
    }

    public Task<IReadOnlyDictionary<Guid, FormaEmVigor>> ObterEmVigorAsync(
        Guid processoId, IReadOnlyCollection<Guid> primeirasBancas, CancellationToken cancellationToken)
    {
        roteiro.Add("lê a forma em vigor");
        return Task.FromResult<IReadOnlyDictionary<Guid, FormaEmVigor>>(primeirasBancas.ToDictionary(
            static banca => banca, banca => DaBanca(processoId, banca).FirstOrDefault()?.ComoFormaEmVigor() ?? FormaEmVigor.SemDefinicao));
    }

    public Task<IReadOnlyList<DefinicaoDaFormaDeEncaminhamento>> ListarMudancasAsync(
        Guid processoId, Guid primeiraBancaId, CancellationToken cancellationToken)
    {
        roteiro.Add("lê as mudanças");
        return Task.FromResult<IReadOnlyList<DefinicaoDaFormaDeEncaminhamento>>([.. DaBanca(processoId, primeiraBancaId)]);
    }

    public void Adicionar(DefinicaoDaFormaDeEncaminhamento definicao)
    {
        roteiro.Add("inclui a definição");
        Definicoes.Add(definicao);
    }

    private IEnumerable<DefinicaoDaFormaDeEncaminhamento> DaBanca(Guid processoId, Guid banca) => Definicoes
        .Where(definicao => definicao.ProcessoSeletivoId == processoId && definicao.BancaId == banca)
        .OrderByDescending(static definicao => definicao.Numero);
}
