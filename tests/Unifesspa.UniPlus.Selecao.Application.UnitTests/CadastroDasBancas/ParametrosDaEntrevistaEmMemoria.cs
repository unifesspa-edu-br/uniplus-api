namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Os parâmetros das entrevistas em memória; anota no roteiro do teste cada operação, na ordem em que acontece.</summary>
internal sealed class ParametrosDaEntrevistaEmMemoria(List<string> roteiro) : IParametrosDaEntrevistaRepository
{
    internal List<DefinicaoDosParametrosDaEntrevista> Definicoes { get; } = [];

    public Task<DefinicaoDosParametrosDaEntrevista?> ObterUltimaAsync(Guid processoId, Guid primeiraBancaId, CancellationToken cancellationToken)
    {
        roteiro.Add("lê os parâmetros");
        return Task.FromResult(Ultima(processoId, primeiraBancaId));
    }

    public Task<IReadOnlyList<DefinicaoDosParametrosDaEntrevista>> ListarHistoricoAsync(
        Guid processoId, IReadOnlyCollection<Guid> primeirasBancas, CancellationToken cancellationToken)
    {
        roteiro.Add("lê o histórico dos parâmetros");
        return Task.FromResult<IReadOnlyList<DefinicaoDosParametrosDaEntrevista>>([.. Definicoes
            .Where(definicao => definicao.ProcessoSeletivoId == processoId && primeirasBancas.Contains(definicao.BancaId))]);
    }

    public Task<IReadOnlyDictionary<Guid, DefinicaoDosParametrosDaEntrevista>> ListarUltimasAsync(
        Guid processoId, IReadOnlyCollection<Guid> primeirasBancas, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<Guid, DefinicaoDosParametrosDaEntrevista>>(primeirasBancas
            .Select(banca => Ultima(processoId, banca)).OfType<DefinicaoDosParametrosDaEntrevista>().ToDictionary(static definicao => definicao.BancaId));

    public void Adicionar(DefinicaoDosParametrosDaEntrevista definicao)
    {
        roteiro.Add("inclui os parâmetros");
        Definicoes.Add(definicao);
    }

    private DefinicaoDosParametrosDaEntrevista? Ultima(Guid processoId, Guid banca) => Definicoes
        .Where(definicao => definicao.ProcessoSeletivoId == processoId && definicao.BancaId == banca).MaxBy(static definicao => definicao.Numero);
}
