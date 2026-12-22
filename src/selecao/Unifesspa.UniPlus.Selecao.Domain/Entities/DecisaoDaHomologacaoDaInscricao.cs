namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DecisaoDaHomologacaoDaInscricao : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid ProcessoSeletivoId { get; private init; }
    public Guid VersaoConfiguracaoId { get; private init; }
    public Guid BancaId { get; private init; }
    public Guid InscricaoId { get; private init; }
    public string ItemDoEdital { get; private init; } = null!;
    public int CicloDoItem { get; private init; }
    public ResultadoDaDecisaoDaHomologacao Resultado { get; private init; }
    public Guid MotivoId { get; private init; }
    public TextoSensivelCifrado? TextoComplementar { get; private init; }
    public string DecididoPor { get; private init; } = null!;
    public string? DecididoPorNome { get; private init; }
    public DateTimeOffset DecididoEm { get; private init; }
    public Guid? SubstituiId { get; private init; }

    private DecisaoDaHomologacaoDaInscricao() { }

    public static Result<DecisaoDaHomologacaoDaInscricao> Registrar(OcorrenciaDoItemDoEdital ocorrencia, Guid inscricaoId,
        Guid versaoConfiguracaoId, Guid bancaId, DecisaoDaBanca decisao, AutoriaDoRegistro autoria, Guid? substituiId)
    {
        ArgumentNullException.ThrowIfNull(ocorrencia);
        ArgumentNullException.ThrowIfNull(decisao);
        ArgumentNullException.ThrowIfNull(autoria);
        ArgumentOutOfRangeException.ThrowIfEqual(inscricaoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(versaoConfiguracaoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(bancaId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(substituiId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(autoria.RegistradoEm, default, nameof(autoria));
        IReadOnlyList<FieldError> erros = decisao.Conferir();
        return erros.Count > 0 ? Result<DecisaoDaHomologacaoDaInscricao>.ValidationFailure(erros)
            : Result<DecisaoDaHomologacaoDaInscricao>.Success(new(ocorrencia, inscricaoId, versaoConfiguracaoId, bancaId, decisao, autoria, substituiId));
    }

    public static DecisaoDaHomologacaoDaInscricao Criar(OcorrenciaDoItemDoEdital ocorrencia, Guid inscricaoId,
        Guid versaoConfiguracaoId, Guid bancaId, DecisaoDaBanca decisao, AutoriaDoRegistro autoria, Guid? substituiId)
    {
        Result<DecisaoDaHomologacaoDaInscricao> registro = Registrar(ocorrencia, inscricaoId, versaoConfiguracaoId, bancaId, decisao, autoria, substituiId);
        return registro.IsSuccess ? registro.Value! : throw new ArgumentException("Decisão da banca inválida.", nameof(decisao));
    }

    private DecisaoDaHomologacaoDaInscricao(OcorrenciaDoItemDoEdital ocorrencia, Guid inscricaoId, Guid versaoConfiguracaoId,
        Guid bancaId, DecisaoDaBanca decisao, AutoriaDoRegistro autoria, Guid? substituiId)
    {
        ProcessoSeletivoId = ocorrencia.ProcessoSeletivoId;
        ItemDoEdital = ocorrencia.ItemDoEdital;
        CicloDoItem = ocorrencia.CicloDoItem;
        InscricaoId = inscricaoId;
        VersaoConfiguracaoId = versaoConfiguracaoId;
        BancaId = bancaId;
        Resultado = decisao.Resultado;
        MotivoId = decisao.MotivoId;
        TextoComplementar = decisao.TextoComplementar;
        DecididoPor = autoria.RegistradoPor;
        DecididoPorNome = autoria.RegistradoPorNome;
        DecididoEm = autoria.RegistradoEm;
        SubstituiId = substituiId;
    }
}
