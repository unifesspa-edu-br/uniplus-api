namespace Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Motivos da análise documental: a subclassificação é opcional e identifica o motivo de quem não envia os documentos,
/// que só pode ser desfavorável. O código e a descrição do motivo são livres.
/// </summary>
public sealed class PoliticaDaAnaliseDocumental : IPoliticaDoTipoDeMotivo
{
    public TipoMotivoDeDecisao Tipo => TipoMotivoDeDecisao.AnaliseDocumental;

    public Result<string?> ConferirSubclassificacao(string? subclassificacao, SentidoDoMotivo? sentido)
    {
        if (string.IsNullOrWhiteSpace(subclassificacao))
        {
            return Result<string?>.Success(null);
        }

        DomainError? recusa = RecusaDa(subclassificacao, sentido);
        return recusa is null ? Result<string?>.Success(subclassificacao) : Result<string?>.Failure(recusa);
    }

    public bool AdmiteSentido(SentidoDoMotivo sentido) => sentido is SentidoDoMotivo.Favoravel or SentidoDoMotivo.Desfavoravel;

    private static DomainError? RecusaDa(string subclassificacao, SentidoDoMotivo? sentido)
    {
        if (!CatalogoDe<SubclassificacaoDaAnaliseDocumental>.TentarObter(subclassificacao, out _))
        {
            return new DomainError(
                MotivoDeDecisaoErrorCodes.SubclassificacaoInvalida,
                "Subclassificação desconhecida para a análise documental. Use "
                + $"{string.Join(", ", CatalogoDe<SubclassificacaoDaAnaliseDocumental>.Todos().Select(static item => item.Codigo))} ou não informe.");
        }

        return sentido is SentidoDoMotivo.Favoravel
            ? new DomainError(MotivoDeDecisaoErrorCodes.SubclassificacaoNaoAdmitida, "A falta de envio dos documentos só vale para motivo desfavorável.")
            : null;
    }
}
