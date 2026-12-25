namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ListaDeConferenciaDaAnalise;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>As escolhas de lista em memória; anota no roteiro do teste cada operação, na ordem em que acontece.</summary>
internal sealed class EscolhasDeListaEmMemoria(List<string> roteiro) : IEscolhaDaListaDeConferenciaRepository
{
    internal List<EscolhaDaListaDeConferencia> Escolhas { get; } = [];

    public Task<EscolhaDaListaDeConferencia?> ObterUltimaAsync(Guid processoId, Guid primeiraBancaId, CancellationToken cancellationToken)
    {
        roteiro.Add("lê a escolha da lista");
        return Task.FromResult(Ultima(processoId, primeiraBancaId));
    }

    public Task<IReadOnlyDictionary<Guid, EscolhaDaListaDeConferencia>> ObterUltimasAsync(
        Guid processoId, IReadOnlyCollection<Guid> primeirasBancas, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<Guid, EscolhaDaListaDeConferencia>>(primeirasBancas
            .Select(banca => Ultima(processoId, banca)).OfType<EscolhaDaListaDeConferencia>().ToDictionary(static escolha => escolha.BancaId));

    public Task<EscolhaDaListaDeConferencia?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Escolhas.SingleOrDefault(escolha => escolha.Id == id));

    public void Adicionar(EscolhaDaListaDeConferencia escolha)
    {
        roteiro.Add("inclui a escolha da lista");
        Escolhas.Add(escolha);
    }

    private EscolhaDaListaDeConferencia? Ultima(Guid processoId, Guid banca) => Escolhas
        .Where(escolha => escolha.ProcessoSeletivoId == processoId && escolha.BancaId == banca).MaxBy(static escolha => escolha.Numero);
}
