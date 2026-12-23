namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>O resultado definitivo que o teste monta no lugar da leitura de produção, e quantas vezes foi lido.</summary>
internal sealed class ResultadoDefinitivoDeTeste : IClassificacaoDefinitivaPublicada
{
    private int _leituras;

    public DefinitivoPublicado Resposta { get; private set; } = new(SituacaoDoDefinitivo.SemDefinitivo, null);

    public int Leituras => Volatile.Read(ref _leituras);

    /// <summary>Publica um resultado em que duas pessoas ocupam vaga do curso, pela modalidade informada.</summary>
    public void Publicar(Guid atoId, Guid ofertaCursoId, string modalidade) => Resposta = new(
        SituacaoDoDefinitivo.ComCalculo,
        new ClassificacaoDefinitiva(
            atoId,
            [Classificado(ofertaCursoId, modalidade, 1), Classificado(ofertaCursoId, modalidade, 2)],
            [new VagasDoCurso(ofertaCursoId, 3, 1)]));

    public Task<DefinitivoPublicado> LerAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _leituras);
        return Task.FromResult(Resposta);
    }

    // A inscrição é a mesma a cada publicação da mesma ordem, para o resumo só mudar pelo que o teste muda.
    private static ClassificadoParaAVaga Classificado(Guid ofertaCursoId, string modalidade, int ordem) => new(
        new Guid(ordem, 0, 0, [0, 0, 0, 0, 0, 0, 0, 0]), ofertaCursoId, modalidade, modalidade, ordem,
        new DesempenhoDoClassificado(ordem, 800.02m, AcrescimoAplicado: null));
}
