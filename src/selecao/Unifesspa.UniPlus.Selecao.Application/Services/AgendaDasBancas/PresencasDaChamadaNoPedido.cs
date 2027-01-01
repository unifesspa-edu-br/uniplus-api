namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

/// <summary>Lê as sessões e os registros antes de consultar os dados gravados.</summary>
internal static class PresencasDaChamadaNoPedido
{
    internal static Result<IReadOnlyList<PresencasPedidas>> Ler(RegistrarPresencasDaChamadaCommand command, out FieldError[] recusas)
    {
        IReadOnlyList<PresencasDaSessaoInformadas> sessoes = command.Sessoes ?? [];
        recusas = [];
        if (sessoes.Count > PresencasNoPedido.Maximo)
            return Result<IReadOnlyList<PresencasPedidas>>.ValidationFailure(
                [new("sessoes", new DomainError(CodigosDeValidacao.Tamanho, $"Informe até {PresencasNoPedido.Maximo} sessões em cada pedido."))]);
        FieldError[] quantidade = [.. DaQuantidade(sessoes)];
        recusas = [.. quantidade, .. DasRepetidas(sessoes),
            .. TextoDigitadoNoPedido.Recusas(command.JustificativaDaCorrecao, "justificativaDaCorrecao", "a justificativa")];
        if (quantidade.Any(static recusa => recusa.Error.Code == CodigosDeValidacao.Tamanho))
            return Result<IReadOnlyList<PresencasPedidas>>.ValidationFailure(recusas);
        PresencasPedidas[] pedidas = [.. sessoes.Select(s => PresencasNoPedido.Ler(s.Registros, null) with
            { JustificativaInformada = !string.IsNullOrWhiteSpace(command.JustificativaDaCorrecao) })];
        recusas = [.. recusas, .. sessoes.SelectMany((sessao, i) => DaSessao(sessao, pedidas[i], i))];
        return Result<IReadOnlyList<PresencasPedidas>>.Success(pedidas);
    }

    private static IEnumerable<FieldError> DaQuantidade(IReadOnlyList<PresencasDaSessaoInformadas> sessoes)
    {
        if (sessoes.Count == 0)
            yield return new("sessoes", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe ao menos uma sessão."));
        if (sessoes.Sum(static s => (long)(s.Registros?.Count ?? 0)) > PresencasNoPedido.Maximo)
            yield return new("sessoes", new DomainError(CodigosDeValidacao.Tamanho, $"Informe até {PresencasNoPedido.Maximo} pessoas em cada pedido."));
    }

    private static IEnumerable<FieldError> DasRepetidas(IReadOnlyList<PresencasDaSessaoInformadas> sessoes)
    {
        var encontradas = new HashSet<Guid>();
        for (int i = 0; i < sessoes.Count; i++)
        {
            if (sessoes[i].SessaoId is { } id && id != Guid.Empty && !encontradas.Add(id))
                yield return new($"sessoes[{i}].sessaoId", new DomainError(CodigosDeValidacao.Regra, "Esta sessão aparece mais de uma vez no pedido. Informe cada sessão uma só vez."));
        }
    }

    private static IEnumerable<FieldError> DaSessao(PresencasDaSessaoInformadas sessao, PresencasPedidas pedidas, int posicao)
    {
        if (sessao.SessaoId is null || sessao.SessaoId == Guid.Empty)
            yield return LeituraDosDadosDaSessao.Obrigatorio($"sessoes[{posicao}].sessaoId", "Informe a sessão.");
        if (sessao.VersaoDaSessao is null)
            yield return LeituraDosDadosDaSessao.Obrigatorio($"sessoes[{posicao}].versaoDaSessao", "Informe a versão da sessão.");
        foreach (FieldError recusa in pedidas.Recusas)
            yield return recusa.NoCaminhoDoItem($"sessoes[{posicao}]");
    }
}
