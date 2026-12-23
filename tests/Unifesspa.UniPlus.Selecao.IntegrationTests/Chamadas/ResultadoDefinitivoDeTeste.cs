namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>O resultado definitivo que o teste monta no lugar da leitura de produção, e quantas vezes foi lido.</summary>
internal sealed class ResultadoDefinitivoDeTeste : IClassificacaoDefinitivaPublicada
{
    private int _leituras;
    private int _leiturasDoFada;

    public DefinitivoPublicado Resposta { get; private set; } = new(SituacaoDoDefinitivo.SemDefinitivo, null);

    public int Leituras => Volatile.Read(ref _leituras);

    /// <summary>Quantas vezes se leu quem pediu o FADA.</summary>
    public int LeiturasDoFada => Volatile.Read(ref _leiturasDoFada);

    /// <summary>As inscrições que pediram o FADA; as demais classificadas não pediram.</summary>
    public IReadOnlyCollection<Guid> PediramOFada { get; set; } = [];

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

    /// <summary>Muda o que o resultado publicado traz de cada classificado, no mesmo ato.</summary>
    public void Mudar(Func<ClassificadoParaAVaga, ClassificadoParaAVaga> mudanca)
    {
        ClassificacaoDefinitiva atual = Resposta.Classificacao!;
        Resposta = Resposta with
        {
            Classificacao = atual with { ClassificadosNasVagas = [.. atual.ClassificadosNasVagas.Select(mudanca)] },
        };
    }

    public Task<DefinitivoPublicado> LerAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _leituras);
        return Task.FromResult(Resposta);
    }

    /// <summary>Cada classificado do curso concorria só na modalidade pela qual ocupou a vaga.</summary>
    public Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> ModalidadesConcorridasAsync(
        Guid processoSeletivoId, Guid ofertaCursoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, IReadOnlyList<string>>>(Resposta.Classificacao!.ClassificadosNasVagas
            .Where(classificado => classificado.OfertaCursoId == ofertaCursoId && inscricaoIds.Contains(classificado.InscricaoId))
            .ToDictionary(
                static classificado => classificado.InscricaoId,
                static classificado => (IReadOnlyList<string>)[classificado.ModalidadeUtilizada]));

    public Task<IReadOnlyDictionary<Guid, bool>> SolicitacoesDoFadaAsync(
        Guid processoSeletivoId, string dadoDeElegibilidade, IReadOnlyCollection<Guid> inscricaoIds,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _leiturasDoFada);
        return Task.FromResult<IReadOnlyDictionary<Guid, bool>>(Resposta.Classificacao!.ClassificadosNasVagas
            .Where(classificado => inscricaoIds.Contains(classificado.InscricaoId))
            .ToDictionary(
                static classificado => classificado.InscricaoId,
                classificado => PediramOFada.Contains(classificado.InscricaoId)));
    }

    private static ClassificadoParaAVaga Classificado(Guid inscricao, Guid ofertaCursoId, string modalidade, int ordem) => new(
        inscricao, ofertaCursoId, modalidade, modalidade, ordem,
        new DesempenhoDoClassificado(ordem, "800.02", AcrescimoAplicado: null));
}
