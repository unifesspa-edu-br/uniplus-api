namespace Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record PedidoDaDecisao(ResultadoDaDecisaoDaHomologacao? Resultado, Guid MotivoId, IReadOnlyList<Guid> InscricaoIds, string? Texto)
{
    public const int LimiteDeInscricoes = InscricoesDoPedidoDeParecer.Limite;

    internal static PedidoDaDecisao De(string? resultado, Guid motivoId, IReadOnlyList<Guid>? inscricaoIds, string? texto) =>
        new(CatalogoDe<ResultadoDaDecisaoDaHomologacao>.TentarObter(resultado?.Trim().ToUpperInvariant(), out ResultadoDaDecisaoDaHomologacao valor) ? valor : null,
            motivoId, inscricaoIds is null ? [] : [.. inscricaoIds], texto);

    internal IReadOnlyList<FieldError> RecusasDaDeclaracao()
    {
        List<FieldError> recusas = [];
        RecusasDoResultado(recusas);
        RecusasDasInscricoes(recusas);
        RecusasDoTexto(recusas);
        return recusas;
    }

    internal TextoSensivel? TextoParaGravar() => Texto is null ? null : TextoSensivel.Criar(Texto);

    private void RecusasDoResultado(List<FieldError> recusas)
    {
        if (Resultado is null)
            recusas.Add(DecisaoDaBanca.RecusaDoResultado("resultado"));
    }

    private void RecusasDasInscricoes(List<FieldError> recusas)
    {
        recusas.AddRange(new InscricoesDoPedidoDeParecer(InscricaoIds).Recusas());
        if (Resultado == ResultadoDaDecisaoDaHomologacao.Indeferida && InscricaoIds.Count > 1)
            recusas.Add(new("inscricaoIds", new DomainError(ParecerDaInscricaoErrorCodes.IndeferimentoEmLote, "O indeferimento é feito em um pedido para cada inscrição.")));
    }

    private void RecusasDoTexto(List<FieldError> recusas)
    {
        if (Texto is not null && Resultado is { } resultado && !DecisaoDaBanca.AdmiteTextoComplementar(resultado))
            recusas.Add(DecisaoDaBanca.RecusaDoTextoNoDeferimento("textoComplementar"));
        else if (TextoComplementarDoParecer.RecusaDoConteudo(Texto) is { } recusa)
            recusas.Add(recusa);
    }
}
