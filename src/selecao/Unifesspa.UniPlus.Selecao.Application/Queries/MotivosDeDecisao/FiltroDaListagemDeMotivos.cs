namespace Unifesspa.UniPlus.Selecao.Application.Queries.MotivosDeDecisao;

using Unifesspa.UniPlus.Application.Abstractions.Consultas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public static class FiltroDaListagemDeMotivos
{
    public const string TipoInvalido = "MotivoDeDecisao.FiltroDeTipoInvalido";
    public const string SubclassificacaoInvalida = "MotivoDeDecisao.FiltroDeSubclassificacaoInvalida";

    public static Result<FiltroDosMotivos> Ler(string? tipo, string? subclassificacao, bool apenasAtivos)
    {
        Result<TipoMotivoDeDecisao?> tipoLido = FiltroPorCodigoPedido.Ler<TipoMotivoDeDecisao>(tipo,
            new DomainError(TipoInvalido, "Tipo inválido. Use um dos códigos publicados para o tipo de motivo."));
        Result<string?> subclassificacaoLida = LerSubclassificacao(subclassificacao);
        List<FieldError> recusas = Recusas(tipoLido, subclassificacaoLida);
        return recusas.Count > 0
            ? Result<FiltroDosMotivos>.ValidationFailure(recusas)
            : Result<FiltroDosMotivos>.Success(new FiltroDosMotivos(tipoLido.Value, subclassificacaoLida.Value, apenasAtivos));
    }

    // A subclassificação é o fundamento, na isenção da taxa, ou a da análise documental: vale o código de qualquer dos dois.
    private static Result<string?> LerSubclassificacao(string? subclassificacao)
    {
        DomainError invalida = new(SubclassificacaoInvalida,
            "Subclassificação inválida. Use um dos códigos publicados para o fundamento de isenção ou para a análise documental.");
        Result<FundamentoIsencao?> fundamento = FiltroPorCodigoPedido.Ler<FundamentoIsencao>(subclassificacao, invalida);
        if (fundamento.IsSuccess)
        {
            return Result<string?>.Success(fundamento.Value?.Codigo());
        }

        Result<SubclassificacaoDaAnaliseDocumental?> daAnalise =
            FiltroPorCodigoPedido.Ler<SubclassificacaoDaAnaliseDocumental>(subclassificacao, invalida);
        return daAnalise.IsSuccess
            ? Result<string?>.Success(daAnalise.Value?.Codigo())
            : Result<string?>.Failure(invalida);
    }

    private static List<FieldError> Recusas(Result<TipoMotivoDeDecisao?> tipo, Result<string?> subclassificacao)
    {
        List<FieldError> recusas = [];
        if (tipo.IsFailure)
        {
            recusas.Add(new FieldError("tipo", tipo.Error!));
        }

        if (subclassificacao.IsFailure)
        {
            recusas.Add(new FieldError("subclassificacao", subclassificacao.Error!));
        }

        return recusas;
    }
}
