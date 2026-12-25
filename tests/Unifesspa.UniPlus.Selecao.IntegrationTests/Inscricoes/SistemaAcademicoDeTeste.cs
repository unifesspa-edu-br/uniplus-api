namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Responde pelo sistema acadêmico o que o teste diz, e conta as consultas que recebeu.</summary>
internal sealed class SistemaAcademicoDeTeste : IConsultaDoVinculoAtivo
{
    private int _consultas;

    /// <summary>Se a pessoa tem vínculo; nulo enquanto o sistema não responde.</summary>
    internal bool? PossuiVinculo { get; set; }

    /// <summary>O que acontece enquanto se espera a resposta.</summary>
    internal Func<Task> DuranteAEspera { get; set; } = static () => Task.CompletedTask;

    internal int Consultas => _consultas;

    public async Task<ResultadoDaConsultaDoVinculo> ConsultarAsync(IReadOnlyCollection<Cpf> cpfs, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _consultas);
        await DuranteAEspera().WaitAsync(cancellationToken);
        return PossuiVinculo is { } possui
            ? new VinculosObtidos(cpfs.ToDictionary(static c => c, _ => possui))
            : new VinculosNaoObtidos(MotivoDaConsultaNaoObtida.Desligada);
    }
}
