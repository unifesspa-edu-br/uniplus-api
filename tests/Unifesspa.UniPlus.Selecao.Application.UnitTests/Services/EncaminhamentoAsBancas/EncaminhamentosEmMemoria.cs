namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.EncaminhamentoAsBancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os encaminhamentos na ordem em que foram gravados, para o teste acompanhar mais de uma pessoa.</summary>
internal sealed class EncaminhamentosEmMemoria : IEncaminhamentosDaConvocacaoRepository
{
    internal List<EncaminhamentoDaConvocacao> Gravados { get; } = [];

    internal List<AvaliacaoDaConvocacao> Avaliacoes { get; } = [];

    internal List<PrimeiroEnvioDaConvocacao> PrimeirosEnvios { get; } = [];

    public Task<IReadOnlyList<PrimeiroEnvioDaConvocacao>> ListarPrimeirosEnviosAsync(
        IReadOnlyCollection<Guid> convocacoes, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<PrimeiroEnvioDaConvocacao>>([.. PrimeirosEnvios.Where(e => convocacoes.Contains(e.ConvocacaoId))
            .GroupBy(static e => (e.ConvocacaoId, e.FormularioCodigo))
            .Select(static grupo => new PrimeiroEnvioDaConvocacao(grupo.Key.ConvocacaoId, grupo.Key.FormularioCodigo, grupo.Min(e => e.Instante)))]);

    public void Adicionar(EncaminhamentoDaConvocacao encaminhamento, AvaliacaoDaConvocacao avaliacao)
    {
        Gravados.Add(encaminhamento);
        Avaliacoes.Add(avaliacao);
    }

    public Task<IReadOnlySet<Guid>> ListarAnalisesJaEncaminhadasAsync(Guid convocacaoId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlySet<Guid>>(
            Gravados.Where(gravado => gravado.ConvocacaoId == convocacaoId).Select(static gravado => gravado.PrimeiraBancaDaAnaliseId).ToHashSet());

    public Task<IReadOnlyDictionary<(Guid ConvocacaoId, Guid PrimeiraBancaDaAnaliseId), Guid>> ListarBancasDasConvocacoesAsync(
        IReadOnlyCollection<Guid> convocacaoIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<(Guid ConvocacaoId, Guid PrimeiraBancaDaAnaliseId), Guid>>(
            Gravados.Where(gravado => convocacaoIds.Contains(gravado.ConvocacaoId))
                .ToDictionary(static gravado => (gravado.ConvocacaoId, gravado.PrimeiraBancaDaAnaliseId), static gravado => gravado.BancaId));

    public Task<IReadOnlyDictionary<Guid, int>> ContarPessoasPorBancaAsync(
        Guid chamadaId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<Guid, int>>(Gravados.Where(gravado => gravado.ChamadaId == chamadaId && bancas.Contains(gravado.BancaId))
            .CountBy(static gravado => gravado.BancaId).ToDictionary());

    public Task<IReadOnlyList<EncaminhamentoDaConvocacao>> ListarDaInscricaoNaChamadaAsync(
        Guid inscricaoId, Guid chamadaId, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<EncaminhamentoDaConvocacao>>(
            [.. Gravados.Where(gravado => gravado.InscricaoId == inscricaoId && gravado.ChamadaId == chamadaId)]);

    /// <summary>As convocações com formulário enviado, na ordem em que a conferência as lê.</summary>
    internal List<EnvioAConferir> Envios { get; } = [];

    /// <summary>Se outra réplica está fazendo a conferência.</summary>
    internal bool ConferenciaOcupada { get; set; }

    public Task<IReadOnlyList<EnvioAConferir>> ListarEnviosAConferirAsync(Guid? depoisDaConvocacaoId, int limite, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<EnvioAConferir>>(
            [.. Envios.Skip(Envios.FindIndex(envio => envio.ConvocacaoId == depoisDaConvocacaoId) + 1).Take(limite)]);

    public Task<bool> TentarExclusividadeDaConferenciaAsync(CancellationToken cancellationToken) => Task.FromResult(!ConferenciaOcupada);
}
