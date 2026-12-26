namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Leva o recurso à forma do contrato.</summary>
internal static class ProjecaoDoRecurso
{
    public static DecisaoContestadaDto Decisao(DecisaoContestada decisao) => new(
        decisao.Lugar.TipoFaseOrigemId, decisao.Lugar.EtapaProcessoId, decisao.TipoDeDecisao.Codigo(), Alvo(decisao.Alvo), decisao.ChamadaId);

    public static ReciboDoRecursoDto Recibo(VersaoRecebida recebida) => new(
        recebida.PrazoDeRecursoId, recebida.NumeroInscricao, recebida.Versao.Numero, recebida.Versao.ApresentadaEm, recebida.Versao.HashIntegridade);

    public static RecursoDto Atual(RecursoLido lido, ArquivosDoRecurso arquivos, DateTimeOffset agora)
    {
        VersaoDoRecurso versao = lido.Recurso.VersaoAtual;
        ConteudoDoRecurso conteudo = versao.Conteudo;

        return new RecursoDto(
            lido.Resultado.Prazo.Id, versao.Numero, versao.ApresentadaEm,
            PodeAlterar: RecusasDoRecursoApresentado.DoPrazo(lido.Resultado.Prazo, agora).Count == 0,
            [.. lido.Recurso.DecisoesAtuais().Select(Decisao)], conteudo.Respostas, Grupos(conteudo),
            [.. conteudo.Aceites.Select(static a => new AceiteDeTermoInput(a.FormularioCodigo, a.Codigo, a.VersaoId, a.HashVersao))],
            ProjecaoDosDocumentosDoRecurso.Atuais(conteudo.Documentos, arquivos, lido.Resultado.Prazo, agora))
        {
            ETag = versao.ETag,
        };
    }

    public static IReadOnlyList<VersaoDoRecursoDto> Versoes(RecursoApresentado recurso)
    {
        int queVale = recurso.VersaoAtual.Numero;

        return
        [
            .. recurso.Versoes.OrderBy(static versao => versao.Numero)
                .Select(versao => new VersaoDoRecursoDto(versao.Numero, versao.ApresentadaEm, Vale: versao.Numero == queVale)),
        ];
    }

    private static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> Grupos(ConteudoDoRecurso conteudo) =>
        conteudo.Grupos.ToDictionary(
            static grupo => grupo.Key,
            static grupo => (IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>)[.. grupo.Value.Select(static o => new OcorrenciaDeGrupoInscricaoInput(o.Id, o.Respostas))],
            StringComparer.Ordinal);

    private static AlvoDoProcedimentoDeRecursoDto? Alvo(AlvoDoProcedimentoDeRecurso? alvo) => alvo?.Tipo switch
    {
        TipoDeAlvoDoProcedimentoDeRecurso.ItemDeAvaliacao => new(Guid.ParseExact(alvo.Valor, "D"), null),
        TipoDeAlvoDoProcedimentoDeRecurso.AreaDoEnem => new(null, alvo.Valor),
        _ => null,
    };
}
