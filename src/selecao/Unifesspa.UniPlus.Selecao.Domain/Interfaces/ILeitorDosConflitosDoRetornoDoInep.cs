namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record NotaDoConflito(string AreaCodigo, decimal Nota, SituacaoDaProvaNoEnem Situacao);

public sealed record AvaliacaoDaLinhaDoConflito(Guid OfertaCursoId, string GrupoAreaEnemCodigo, decimal SomaPonderada, decimal SomaDosPesos, bool Completada = false);

public sealed record LinhaDoConflito(Guid Id, int NumeroDaLinha, string NumeroDeInscricaoNoEnem,
    IReadOnlyList<NotaDoConflito> Notas, IReadOnlyList<AvaliacaoDaLinhaDoConflito> Avaliacoes);

public sealed record DecisaoVigenteDoConflito(Guid Id, Guid OfertaCursoId, Guid LinhaDoConflitoId,
    int NumeroDaLinha, string? DecididoPorNome, DateTimeOffset DecididoEm, TextoSensivelCifrado Justificativa);

public sealed record InscricaoDoConflito(Guid Id, string? NumeroDeInscricao, Guid VersaoFormularioId, Guid? PrimeiraOpcao, Guid? SegundaOpcao);

public sealed record ConflitoDoRetornoDoInep(Guid OcorrenciaId, Guid LoteId, InscricaoDoConflito Inscricao,
    bool Vigente, IReadOnlyList<Guid> CursosAtuais, IReadOnlyList<LinhaDoConflito> Linhas, IReadOnlyList<DecisaoVigenteDoConflito> Decisoes);

public interface ILeitorDosConflitosDoRetornoDoInep
{
    Task<IReadOnlyList<ConflitoDoRetornoDoInep>> ListarAsync(Guid processoSeletivoId, Guid etapaProcessoId,
        string edicaoCodigo, CancellationToken cancellationToken = default);

    Task<ConflitoDoRetornoDoInep?> ObterAsync(Guid processoSeletivoId, Guid etapaProcessoId,
        string edicaoCodigo, Guid ocorrenciaId, CancellationToken cancellationToken = default);
    Task<ConflitoDoRetornoDoInep?> ObterParaDecisaoAsync(Guid processoSeletivoId, Guid etapaProcessoId,
        string edicaoCodigo, Guid ocorrenciaId, CancellationToken cancellationToken = default);

}
