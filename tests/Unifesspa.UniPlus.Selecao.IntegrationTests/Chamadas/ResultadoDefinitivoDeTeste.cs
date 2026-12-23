namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>O resultado definitivo que o teste monta no lugar da leitura de produção, e quantas vezes foi lido.</summary>
internal sealed class ResultadoDefinitivoDeTeste : IClassificacaoDefinitivaPublicada
{
    private int _leituras;

    public DefinitivoPublicado Resposta { get; private set; } = new(SituacaoDoDefinitivo.SemDefinitivo, null);

    public int Leituras => Volatile.Read(ref _leituras);

    /// <summary>
    /// Publica um resultado em que as inscrições informadas ocupam vaga do curso, pela modalidade informada, na ordem em
    /// que chegam.
    /// </summary>
    public void Publicar(Guid atoId, Guid ofertaCursoId, string modalidade, params Guid[] inscricoes) => Resposta = new(
        SituacaoDoDefinitivo.ComCalculo,
        new ClassificacaoDefinitiva(
            atoId,
            [.. inscricoes.Select((inscricao, indice) => Classificado(inscricao, ofertaCursoId, modalidade, indice + 1))],
            [new VagasDoCurso(ofertaCursoId, 3, 3 - inscricoes.Length)]));

    public Task<DefinitivoPublicado> LerAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _leituras);
        return Task.FromResult(Resposta);
    }

    private static ClassificadoParaAVaga Classificado(Guid inscricao, Guid ofertaCursoId, string modalidade, int ordem) => new(
        inscricao, ofertaCursoId, modalidade, modalidade, ordem,
        new DesempenhoDoClassificado(ordem, 800.02m, AcrescimoAplicado: null));
}
