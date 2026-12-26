namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Mappings;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O corpo do pedido na forma do domínio, antes de qualquer conferência com o edital.</summary>
public sealed record CorpoDoRecurso(IReadOnlyList<DecisaoContestada> Decisoes, PreenchimentoDoCandidato Preenchimento)
{
    /// <summary>Lê o corpo; recusa o que não tem forma, como a decisão sem lugar ou o grupo nulo.</summary>
    public static Result<CorpoDoRecurso> De(RecursoRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>> grupos = InscricaoRequestMapper.ParaGrupos(request.Grupos);
        Result<List<AceiteDeTermo>> aceites = InscricaoRequestMapper.ParaAceites(request.Aceites);
        DecisaoContestada?[] decisoes = [.. (request.Decisoes ?? []).Select(LerDecisao)];
        FieldError[] recusas = [.. DecisoesSemForma(decisoes), .. Recusas(grupos), .. Recusas(aceites)];

        return recusas.Length > 0
            ? Result<CorpoDoRecurso>.ValidationFailure(recusas)
            : Result<CorpoDoRecurso>.Success(new([.. decisoes.OfType<DecisaoContestada>()], Preencher(request, grupos.Value!, aceites.Value!)));
    }

    private static PreenchimentoDoCandidato Preencher(
        RecursoRequest request, Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos, List<AceiteDeTermo> aceites)
    {
        Dictionary<string, JsonElement> respostas = InscricaoRequestMapper.ParaRespostas(request.Respostas);
        AceiteDeTermo[] emOrdem =
        [
            .. aceites.OrderBy(static a => a.FormularioCodigo, StringComparer.Ordinal).ThenBy(static a => a.Codigo, StringComparer.Ordinal),
        ];

        return PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), respostas, grupos, emOrdem);
    }

    private static IReadOnlyList<FieldError> Recusas<T>(Result<T> lido) => lido.IsFailure ? lido.Errors : [];

    private static IEnumerable<FieldError> DecisoesSemForma(DecisaoContestada?[] decisoes) =>
        decisoes.Index().Where(static par => par.Item is null).Select(static par => RecusasDoRecursoApresentado.DecisaoNaoContestavel(par.Index));

    private static DecisaoContestada? LerDecisao(DecisaoContestadaDto? informada)
    {
        if (informada is null || Lugar(informada) is not { } lugar || CodigoLidoDoPedido.Ler<TipoMotivoDeDecisao>(informada.TipoDeDecisao) is not { } tipo)
        {
            return null;
        }

        return TentarLerAlvo(informada.Alvo, out AlvoDoProcedimentoDeRecurso? alvo) && informada.ChamadaId != Guid.Empty
            ? DecisaoContestada.Criar(lugar, tipo, alvo, informada.ChamadaId)
            : null;
    }

    private static LugarDaDecisao? Lugar(DecisaoContestadaDto informada) => (informada.TipoFaseOrigemId, informada.EtapaProcessoId) switch
    {
        ({ } fase, null) when fase != Guid.Empty => LugarDaDecisao.DaFase(fase),
        (null, { } etapa) when etapa != Guid.Empty => LugarDaDecisao.DaEtapa(etapa),
        _ => null,
    };

    private static bool TentarLerAlvo(AlvoDoProcedimentoDeRecursoDto? informado, out AlvoDoProcedimentoDeRecurso? alvo)
    {
        alvo = informado switch
        {
            { ItemDeAvaliacaoId: { } item, AreaDoEnem: null } => AlvoDoProcedimentoDeRecurso.DoItem(item),
            { ItemDeAvaliacaoId: null, AreaDoEnem: { } area } when !string.IsNullOrWhiteSpace(area) => AlvoDoProcedimentoDeRecurso.DaArea(area),
            _ => null,
        };

        return alvo is not null || informado is null;
    }
}
