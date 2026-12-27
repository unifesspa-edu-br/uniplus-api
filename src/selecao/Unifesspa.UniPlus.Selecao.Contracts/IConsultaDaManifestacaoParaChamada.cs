namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Consulta as inscrições impedidas de disputar a chamada por falta de manifestação.</summary>
public interface IConsultaDaManifestacaoParaChamada
{
    Task<ResultadoDaManifestacaoParaChamada> ConsultarAsync(Guid processoSeletivoId, int numeroDaChamada,
        DateTimeOffset instante, IReadOnlyCollection<Guid> inscricoes, IReadOnlyCollection<Guid> convocadas,
        CancellationToken cancellationToken = default);
}

/// <summary>Inscrições fora da disputa e indicação de prazo ainda não registrado.</summary>
public sealed record ResultadoDaManifestacaoParaChamada(IReadOnlySet<Guid> InscricoesForaDaDisputa, bool PrazoNaoRegistrado);
