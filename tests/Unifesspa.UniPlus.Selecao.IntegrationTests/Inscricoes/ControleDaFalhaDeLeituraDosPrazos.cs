namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class ControleDaFalhaDeLeituraDosPrazos(Guid processo, Guid outro, bool processoPrimeiro)
{
    private readonly Lock _trava = new();
    private readonly List<string> _consultas = [];
    private bool _falhar = true;
    private bool _primeiraEncontrou;
    private bool _falhaOcorreu;
    internal Guid Processo => processo;
    internal Guid[] Ordem => processoPrimeiro ? [processo, outro] : [outro, processo];
    internal bool FalhaOcorreu { get { lock (_trava) return _falhaOcorreu; } }
    internal bool PrimeiraEncontrou { get { lock (_trava) return _primeiraEncontrou; } }
    internal string[] Consultas { get { lock (_trava) return [.. _consultas]; } }
    internal void Desativar() { lock (_trava) _falhar = false; }

    internal bool AntesDaConsulta(string formulario)
    {
        lock (_trava)
        {
            _consultas.Add(formulario);
            bool falha = _falhar && _consultas.Count == 2 && _primeiraEncontrou;
            if (falha) _falhaOcorreu = true;
            return falha;
        }
    }

    internal void RegistrarResultado(IReadOnlyList<Guid> ids)
    {
        lock (_trava)
        {
            if (_consultas.Count == 1) _primeiraEncontrou = ids.Count > 0;
        }
    }
}

internal sealed class RepositorioComFalhaDeLeituraDosPrazos(IEncerramentoDoPrazoRepository original, ControleDaFalhaDeLeituraDosPrazos controle) : IEncerramentoDoPrazoRepository
{
    public Task<IReadOnlyList<Guid>> ListarProcessosAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Guid>>(controle.Ordem);
    public async Task<IReadOnlyList<Guid>> ListarPreenchimentosAsync(Guid processoId, string formulario, DateTimeOffset fim, int limite, CancellationToken cancellationToken)
    {
        if (processoId == controle.Processo && controle.AntesDaConsulta(formulario))
            throw new InvalidOperationException("Falha de leitura de teste.");
        IReadOnlyList<Guid> ids = await original.ListarPreenchimentosAsync(processoId, formulario, fim, limite, cancellationToken);
        if (processoId == controle.Processo) controle.RegistrarResultado(ids);
        return ids;
    }
    public Task<IReadOnlyList<Guid>> ListarProcessosDasConvocacoesAsync(CancellationToken cancellationToken) => original.ListarProcessosDasConvocacoesAsync(cancellationToken);
    public Task<bool> TemEnvioDeConvocacaoAsync(Guid processoId, string formulario, DateTimeOffset fim, CancellationToken cancellationToken) => original.TemEnvioDeConvocacaoAsync(processoId, formulario, fim, cancellationToken);
    public Task<IReadOnlyList<Guid>> ListarPreenchimentosDasConvocacoesAsync(Guid processoId, string formulario, IReadOnlyCollection<Guid> convocacoes, int limite, CancellationToken cancellationToken) => original.ListarPreenchimentosDasConvocacoesAsync(processoId, formulario, convocacoes, limite, cancellationToken);
    public Task<ContextoDoEncerramento?> ObterAsync(Guid preenchimentoId, CancellationToken cancellationToken) => original.ObterAsync(preenchimentoId, cancellationToken);
    public void MarcarEncerrado(Guid preenchimentoId, DateTimeOffset fim) => original.MarcarEncerrado(preenchimentoId, fim);
}
