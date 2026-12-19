namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DecisaoDoConflitoDoInep : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid OcorrenciaId { get; private init; }
    public Guid OfertaCursoId { get; private init; }
    public Guid LinhaDoConflitoId { get; private init; }
    public TextoSensivelCifrado Justificativa { get; private init; } = null!;
    public string DecididoPor { get; private init; } = null!;
    public string? DecididoPorNome { get; private init; }
    public DateTimeOffset DecididoEm { get; private init; }
    public Guid BancaId { get; private init; }
    public Guid VersaoConfiguracaoId { get; private init; }
    public Guid? SubstituiId { get; private init; }

    private DecisaoDoConflitoDoInep() { }

    public static Result<DecisaoDoConflitoDoInep> Registrar(AvaliacaoDoConflito avaliacao, Guid versaoConfiguracaoId,
        Guid bancaId, TextoSensivelCifrado justificativa, AutoriaDoRegistro autoria, Guid? substituiId)
    {
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentNullException.ThrowIfNull(justificativa);
        ArgumentNullException.ThrowIfNull(autoria);
        ArgumentOutOfRangeException.ThrowIfEqual(versaoConfiguracaoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(bancaId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(substituiId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(autoria.RegistradoEm, default, nameof(autoria));
        return Result<DecisaoDoConflitoDoInep>.Success(new(avaliacao, versaoConfiguracaoId, bancaId, justificativa, autoria, substituiId));
    }

    public static DecisaoDoConflitoDoInep Criar(AvaliacaoDoConflito avaliacao, Guid versaoConfiguracaoId,
        Guid bancaId, TextoSensivelCifrado justificativa, AutoriaDoRegistro autoria, Guid? substituiId)
    {
        Result<DecisaoDoConflitoDoInep> registro = Registrar(avaliacao, versaoConfiguracaoId, bancaId, justificativa, autoria, substituiId);
        return registro.IsSuccess ? registro.Value! : throw new ArgumentException("Decisão do conflito inválida.", nameof(avaliacao));
    }

    private DecisaoDoConflitoDoInep(AvaliacaoDoConflito avaliacao, Guid versaoConfiguracaoId,
        Guid bancaId, TextoSensivelCifrado justificativa, AutoriaDoRegistro autoria, Guid? substituiId)
    {
        OcorrenciaId = avaliacao.OcorrenciaId;
        OfertaCursoId = avaliacao.OfertaCursoId;
        LinhaDoConflitoId = avaliacao.LinhaDoConflitoId;
        Justificativa = justificativa;
        DecididoPor = autoria.RegistradoPor;
        DecididoPorNome = autoria.RegistradoPorNome;
        DecididoEm = autoria.RegistradoEm;
        BancaId = bancaId;
        VersaoConfiguracaoId = versaoConfiguracaoId;
        SubstituiId = substituiId;
    }
}
