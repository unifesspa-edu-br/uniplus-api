namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed record DecisaoDaBanca
{
    public DecisaoDaBanca(ResultadoDaDecisaoDaHomologacao resultado, Guid motivoId, TextoSensivelCifrado? textoComplementar)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(motivoId, Guid.Empty);
        Resultado = resultado;
        MotivoId = motivoId;
        TextoComplementar = textoComplementar;
    }

    public ResultadoDaDecisaoDaHomologacao Resultado { get; }
    public Guid MotivoId { get; }
    public TextoSensivelCifrado? TextoComplementar { get; }

    public static bool AdmiteTextoComplementar(ResultadoDaDecisaoDaHomologacao resultado) =>
        resultado == ResultadoDaDecisaoDaHomologacao.Indeferida;

    public static SentidoDoMotivo SentidoDoMotivoDe(ResultadoDaDecisaoDaHomologacao resultado) => resultado switch
    {
        ResultadoDaDecisaoDaHomologacao.Deferida => SentidoDoMotivo.Favoravel,
        ResultadoDaDecisaoDaHomologacao.Indeferida => SentidoDoMotivo.Desfavoravel,
        _ => throw new ArgumentOutOfRangeException(nameof(resultado)),
    };

    public static FieldError RecusaDoResultado(string campo) =>
        new(campo, new DomainError(ParecerDaInscricaoErrorCodes.ResultadoDaDecisaoInvalido, "Informe um resultado válido."));

    public static FieldError RecusaDoTextoNoDeferimento(string campo) =>
        new(campo, new DomainError(ParecerDaInscricaoErrorCodes.TextoNaoAdmitidoNoDeferimento, "O texto complementar não é admitido no deferimento."));

    public IReadOnlyList<FieldError> Conferir()
    {
        List<FieldError> erros = [];
        if (!Enum.IsDefined(Resultado))
            erros.Add(RecusaDoResultado("resultado"));
        else if (!AdmiteTextoComplementar(Resultado) && TextoComplementar is not null)
            erros.Add(RecusaDoTextoNoDeferimento("textoComplementar"));
        return erros;
    }
}
