namespace Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

/// <summary>Filtros da consulta da apuração.</summary>
public static class FiltroPedidoDaApuracao
{
    public static Result<FiltroDaApuracao> Resolver(string? sugestao, string? situacaoDoParecer, string? numeroDaInscricao)
    {
        SugestaoPedida? sugestaoLida = LerSugestao(sugestao);
        SituacaoDoParecerPedida? parecerLido = LerParecer(situacaoDoParecer);
        List<FieldError> recusas = Recusas(sugestaoLida, parecerLido, numeroDaInscricao);
        return recusas.Count > 0
            ? Result<FiltroDaApuracao>.ValidationFailure(recusas)
            : Result<FiltroDaApuracao>.Success(new(sugestaoLida!.Value, parecerLido!.Value, string.IsNullOrEmpty(numeroDaInscricao) ? null : numeroDaInscricao));
    }

    private static SugestaoPedida? LerSugestao(string? sugestao) => sugestao switch
    {
        null or "todas" => SugestaoPedida.Todas,
        "deferir" => SugestaoPedida.Deferir,
        "nao-deferir" => SugestaoPedida.NaoDeferir,
        "sem-sugestao" => SugestaoPedida.SemSugestao,
        _ => null,
    };

    private static SituacaoDoParecerPedida? LerParecer(string? valor) => valor switch
    {
        null or "todas" => SituacaoDoParecerPedida.Todas,
        "sem-parecer" => SituacaoDoParecerPedida.SemParecer,
        "com-parecer" => SituacaoDoParecerPedida.ComParecer,
        _ => null,
    };

    private static List<FieldError> Recusas(SugestaoPedida? sugestao, SituacaoDoParecerPedida? parecer, string? numeroDaInscricao)
    {
        List<FieldError> recusas = [];
        if (sugestao is null)
        {
            recusas.Add(new("sugestao", new(CodigosDeValidacao.Formato, "Sugestão inválida.")));
        }
        if (parecer is null)
        {
            recusas.Add(new("situacaoDoParecer", new(CodigosDeValidacao.Formato, "Situação do parecer inválida.")));
        }
        if (numeroDaInscricao?.Length > 20)
        {
            recusas.Add(new("numeroDaInscricao", new(CodigosDeValidacao.Tamanho, "O número de inscrição deve ter no máximo 20 caracteres.")));
        }
        return recusas;
    }
}
