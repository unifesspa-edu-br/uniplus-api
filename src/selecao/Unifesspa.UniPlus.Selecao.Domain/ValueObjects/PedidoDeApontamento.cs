namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// O que a banca informa para apontar um erro no cálculo da classificação: o texto e, quando o erro é de uma pessoa num curso, os dois.
/// Sem pessoa nem curso, o erro é do cálculo inteiro.
/// </summary>
public sealed class PedidoDeApontamento(Guid? inscricaoId, Guid? ofertaCursoOrigemId, string? textoDoErro)
{
    public Guid? InscricaoId { get; } = inscricaoId;
    public Guid? OfertaCursoOrigemId { get; } = ofertaCursoOrigemId;

    /// <summary>Em claro, só até ser cifrado para gravar.</summary>
    public string? TextoDoErro { get; } = textoDoErro;

    /// <summary>Nula quando o erro é do cálculo inteiro ou quando só um dos dois foi informado.</summary>
    public PessoaNoCurso? Pessoa => InscricaoId is { } inscricao && OfertaCursoOrigemId is { } oferta ? new(inscricao, oferta) : null;

    public bool AlvoIncompleto => InscricaoId is null != OfertaCursoOrigemId is null;

    public bool TextoValido => TextoDoErro is { Length: <= TextoSensivel.TamanhoMaximoEmCaracteres } && TextoSensivel.EhValido(TextoDoErro);

    /// <summary>As recusas que dependem só do que foi informado, todas juntas.</summary>
    public IReadOnlyList<FieldError> RecusasDaDeclaracao()
    {
        List<FieldError> recusas = [];
        if (!TextoValido)
            recusas.Add(new("textoDoErro", new DomainError(ApontamentoDaClassificacaoErrorCodes.TextoInvalido,
                $"O texto do erro é obrigatório e tem no máximo {TextoSensivel.TamanhoMaximoEmCaracteres} caracteres.")));
        if (AlvoIncompleto)
            recusas.Add(new(InscricaoId is null ? "inscricaoId" : "ofertaCursoOrigemId", new DomainError(
                ApontamentoDaClassificacaoErrorCodes.AlvoIncompleto, "Informe a inscrição e o curso juntos, ou nenhum dos dois.")));
        return recusas;
    }

    public override string ToString() => nameof(PedidoDeApontamento);
}
