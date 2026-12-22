namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Uma decisão que o recurso contesta. Entra com uma versão do recurso e não sai mais: o recurso não tem desistência
/// (UNI-REQ-0272), e o julgamento responde a cada decisão contestada.
/// </summary>
public sealed class DecisaoContestadaNoRecurso : IForensicEntity
{
    private DecisaoContestadaNoRecurso() { }

    private DecisaoContestadaNoRecurso(RecursoApresentado recurso, DecisaoContestada decisao)
    {
        RecursoId = recurso.Id;
        ProcessoSeletivoId = recurso.ProcessoSeletivoId;
        InscricaoId = recurso.InscricaoId;
        TipoFaseOrigemId = decisao.Lugar.TipoFaseOrigemId;
        EtapaProcessoId = decisao.Lugar.EtapaProcessoId;
        TipoDeDecisao = decisao.TipoDeDecisao;
        TipoDoAlvo = decisao.Alvo?.Tipo;
        Alvo = decisao.Alvo?.Valor;
        ChamadaId = decisao.ChamadaId;
    }

    public Guid Id { get; private init; }

    public Guid RecursoId { get; private init; }

    public Guid ProcessoSeletivoId { get; private init; }

    public Guid InscricaoId { get; private init; }

    public Guid? TipoFaseOrigemId { get; private init; }

    public Guid? EtapaProcessoId { get; private init; }

    public TipoMotivoDeDecisao TipoDeDecisao { get; private init; }

    public TipoDeAlvoDoProcedimentoDeRecurso? TipoDoAlvo { get; private init; }

    public string? Alvo { get; private init; }

    public Guid? ChamadaId { get; private init; }

    /// <summary>O número da versão do recurso em que a pessoa passou a contestar esta decisão.</summary>
    public int VersaoEmQueEntrou { get; private init; }

    /// <summary>A decisão contestada, comparável pelo valor.</summary>
    public DecisaoContestada Decisao => DecisaoContestada.Criar(
        EtapaProcessoId is { } etapa ? LugarDaDecisao.DaEtapa(etapa) : LugarDaDecisao.DaFase(TipoFaseOrigemId!.Value),
        TipoDeDecisao, AlvoGravado(), ChamadaId);

    public static DecisaoContestadaNoRecurso Nova(RecursoApresentado recurso, DecisaoContestada decisao, int versao, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(recurso);
        ArgumentNullException.ThrowIfNull(decisao);

        return new(recurso, decisao) { Id = Guid.CreateVersion7(agora), VersaoEmQueEntrou = versao };
    }

    private AlvoDoProcedimentoDeRecurso? AlvoGravado() => TipoDoAlvo switch
    {
        null => null,
        TipoDeAlvoDoProcedimentoDeRecurso.ItemDeAvaliacao => AlvoDoProcedimentoDeRecurso.DoItem(Guid.Parse(Alvo!)),
        TipoDeAlvoDoProcedimentoDeRecurso.AreaDoEnem => AlvoDoProcedimentoDeRecurso.DaArea(Alvo!),
        _ => throw new InvalidOperationException($"O tipo de alvo gravado na decisão contestada {Id} não existe."),
    };
}
