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

    public IReadOnlyList<FieldError> Conferir()
    {
        List<FieldError> erros = [];
        if (!Enum.IsDefined(Resultado))
            erros.Add(new("resultado", new DomainError(HomologacaoDasInscricoesErrorCodes.ResultadoDaDecisaoInvalido, "Informe um resultado válido.")));
        if (Resultado == ResultadoDaDecisaoDaHomologacao.Deferida && TextoComplementar is not null)
            erros.Add(new("textoComplementar", new DomainError(HomologacaoDasInscricoesErrorCodes.TextoComplementarSoNoIndeferimento, "O texto complementar só é permitido no indeferimento.")));
        return erros;
    }
}
