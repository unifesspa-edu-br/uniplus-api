namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>As durações da entrevista em memória; anota no roteiro do teste cada operação, na ordem em que acontece.</summary>
internal sealed class DuracoesDaEntrevistaEmMemoria(List<string> roteiro) : IDuracaoDaEntrevistaRepository
{
    internal List<DefinicaoDaDuracaoDaEntrevista> Definicoes { get; } = [];

    public Task<DefinicaoDaDuracaoDaEntrevista?> ObterUltimaAsync(Guid processoId, Guid primeiraBancaId, CancellationToken cancellationToken)
    {
        roteiro.Add("lê a duração");
        return Task.FromResult(Ultima(processoId, primeiraBancaId));
    }

    public Task<IReadOnlyDictionary<Guid, DefinicaoDaDuracaoDaEntrevista>> ListarUltimasAsync(
        Guid processoId, IReadOnlyCollection<Guid> primeirasBancas, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<Guid, DefinicaoDaDuracaoDaEntrevista>>(primeirasBancas
            .Select(banca => Ultima(processoId, banca)).OfType<DefinicaoDaDuracaoDaEntrevista>().ToDictionary(static definicao => definicao.BancaId));

    public void Adicionar(DefinicaoDaDuracaoDaEntrevista definicao)
    {
        roteiro.Add("inclui a duração");
        Definicoes.Add(definicao);
    }

    private DefinicaoDaDuracaoDaEntrevista? Ultima(Guid processoId, Guid banca) => Definicoes
        .Where(definicao => definicao.ProcessoSeletivoId == processoId && definicao.BancaId == banca).MaxBy(static definicao => definicao.Numero);
}
