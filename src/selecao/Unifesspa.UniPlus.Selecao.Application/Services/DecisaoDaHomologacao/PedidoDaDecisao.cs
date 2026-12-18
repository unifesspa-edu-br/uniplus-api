namespace Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record PedidoDaDecisao(ResultadoDaDecisaoDaHomologacao? Resultado, Guid MotivoId, IReadOnlyList<Guid> InscricaoIds, string? Texto)
{
    public const int LimiteDeInscricoes = 1000;
    public const int LimiteDoTexto = 500;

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
        if (InscricaoIds.Count == 0)
            recusas.Add(Recusa("inscricaoIds", ParecerDaInscricaoErrorCodes.SemInscricoes, "Informe ao menos uma inscrição."));
        if (InscricaoIds.Count > LimiteDeInscricoes)
            recusas.Add(Recusa("inscricaoIds", ParecerDaInscricaoErrorCodes.LoteAcimaDoLimite,
                $"O pedido aceita no máximo {LimiteDeInscricoes.ToString("N0", CultureInfo.GetCultureInfo("pt-BR"))} inscrições."));
        HashSet<Guid> vistos = [];
        for (int i = 0; i < InscricaoIds.Count; i++)
            if (!vistos.Add(InscricaoIds[i]))
                recusas.Add(Recusa($"inscricaoIds[{i}]", ParecerDaInscricaoErrorCodes.InscricoesRepetidas, "A inscrição aparece mais de uma vez no pedido."));
        if (Resultado == ResultadoDaDecisaoDaHomologacao.Indeferida && InscricaoIds.Count > 1)
            recusas.Add(Recusa("inscricaoIds", ParecerDaInscricaoErrorCodes.IndeferimentoEmLote, "O indeferimento é feito em um pedido para cada inscrição."));
    }

    private void RecusasDoTexto(List<FieldError> recusas)
    {
        if (Texto is null) return;
        if (Resultado is { } resultado && !DecisaoDaBanca.AdmiteTextoComplementar(resultado))
            recusas.Add(DecisaoDaBanca.RecusaDoTextoNoDeferimento("textoComplementar"));
        else if (Texto.Length > LimiteDoTexto || !TextoSensivel.EhValido(Texto))
            recusas.Add(Recusa("textoComplementar", ParecerDaInscricaoErrorCodes.TextoInvalido, "O texto complementar está vazio ou acima do tamanho permitido."));
    }

    private static FieldError Recusa(string campo, string codigo, string mensagem) => new(campo, new DomainError(codigo, mensagem));
}
