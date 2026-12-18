namespace Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record InscricoesAptas(IReadOnlyList<InscricaoDoPedido> Aptas,
    IReadOnlyDictionary<Guid, DecisaoVigenteDaInscricao> Vigentes,
    IReadOnlyList<DadoCalculadoAGravar> CalculadosAGravar, IReadOnlyList<FieldError> Recusas);

internal sealed class ConferenciaDasInscricoesDaDecisao(DisponibilidadeDasInscricoes disponibilidade,
    IApuracaoDaHomologacao apuracao, IDecisoesDaHomologacaoRepository decisoes, ComparacaoDoParecer comparacao)
{
    internal async Task<InscricoesAptas> ConferirAsync(PedidoDaDecisao pedido, CondicoesDoAto condicoes, DateTimeOffset instante, CancellationToken ct)
    {
        if (condicoes.Versao is null || condicoes.FiltroDaBanca is null) return new([], new Dictionary<Guid, DecisaoVigenteDaInscricao>(), [], []);
        InscricoesDisponiveis selecionadas = await disponibilidade.SelecionarAsync(condicoes.ProcessoId, condicoes.FiltroDaBanca, pedido.InscricaoIds, ct).ConfigureAwait(false);
        if (condicoes.Homologacao is null || selecionadas.Disponiveis.Count == 0) return new(selecionadas.Disponiveis, new Dictionary<Guid, DecisaoVigenteDaInscricao>(), [], selecionadas.Recusas);
        return await ConferirDisponiveisAsync(pedido, condicoes, selecionadas, instante, ct).ConfigureAwait(false);
    }

    private async Task<InscricoesAptas> ConferirDisponiveisAsync(PedidoDaDecisao pedido, CondicoesDoAto condicoes,
        InscricoesDisponiveis selecionadas, DateTimeOffset instante, CancellationToken ct)
    {
        IReadOnlyList<InscricaoDoPedido> disponiveis = selecionadas.Disponiveis;
        ResultadoDaApuracao resultado = await ApurarAsync(pedido, condicoes, disponiveis, instante, ct).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, DecisaoVigenteDaInscricao> vigentes = await decisoes.ObterVigentesAsync(condicoes.Homologacao!.Ocorrencia, Ids(disponiveis), ct).ConfigureAwait(false);
        FieldError[] indisponiveis = [.. selecionadas.Recusas, .. resultado.Indisponiveis.OrderBy(Posicao)];
        IReadOnlyList<FieldError> repetidos = await ConferirRepeticoesAsync(pedido, disponiveis, vigentes, indisponiveis, ct).ConfigureAwait(false);
        FieldError[] recusas = [.. indisponiveis.OrderBy(Posicao), .. resultado.SemSugestao.OrderBy(Posicao), .. resultado.Outras.OrderBy(Posicao), .. repetidos];
        HashSet<string?> campos = [.. recusas.Where(static r => r.Field is not null).Select(static r => r.Field)];
        return new([.. disponiveis.Where(i => !campos.Contains(Campo(i.Posicao)))], vigentes, resultado.Calculados, recusas);
    }

    private sealed record ResultadoDaApuracao(IReadOnlyList<FieldError> Indisponiveis, IReadOnlyList<FieldError> SemSugestao,
        IReadOnlyList<FieldError> Outras, IReadOnlyList<DadoCalculadoAGravar> Calculados);

    private async Task<ResultadoDaApuracao> ApurarAsync(PedidoDaDecisao pedido, CondicoesDoAto condicoes,
        IReadOnlyList<InscricaoDoPedido> disponiveis, DateTimeOffset instante, CancellationToken ct)
    {
        if (pedido.Resultado != ResultadoDaDecisaoDaHomologacao.Deferida) return new([], [], [], []);
        Result<PropostasDaHomologacao> resultado = await apuracao.ApurarAsync(condicoes.Homologacao!.Ocorrencia,
            condicoes.Versao!.NumeroDaVersao, Ids(disponiveis), instante, ct).ConfigureAwait(false);
        return resultado.IsFailure ? Reapontar(resultado.Errors, disponiveis) : DasPropostas(resultado.Value!, disponiveis);
    }

    private static ResultadoDaApuracao DasPropostas(PropostasDaHomologacao propostas, IReadOnlyList<InscricaoDoPedido> disponiveis)
    {
        Dictionary<Guid, int> posicoes = disponiveis.ToDictionary(static i => i.Resumo.Id, static i => i.Posicao);
        FieldError[] recusas = [.. propostas.Propostas.Where(static p => p.Sugestao != SugestaoDaHomologacao.Deferir)
            .Select(p => Recusa(posicoes[p.InscricaoId], ParecerDaInscricaoErrorCodes.DeferimentoSemSugestao, "A inscrição não tem sugestão favorável de deferimento."))];
        return new([], recusas, [], propostas.CalculadosAGravar);
    }

    private static ResultadoDaApuracao Reapontar(IReadOnlyList<FieldError> erros, IReadOnlyList<InscricaoDoPedido> disponiveis)
    {
        Dictionary<string, int> posicoes = disponiveis.Select((item, indice) => (item.Posicao, Campo: Campo(indice)))
            .ToDictionary(static item => item.Campo, static item => item.Posicao, StringComparer.Ordinal);
        List<FieldError> indisponiveis = [];
        List<FieldError> outras = [];
        foreach (FieldError erro in erros) Classificar(erro, posicoes, indisponiveis, outras);
        return new(indisponiveis, [], outras, []);
    }

    private static void Classificar(FieldError erro, Dictionary<string, int> posicoes, List<FieldError> indisponiveis, List<FieldError> outras)
    {
        if (erro.Field is null || !posicoes.TryGetValue(erro.Field, out int posicao)) { outras.Add(new(null, erro.Error)); return; }
        if (EhIndisponivel(erro.Error.Code)) indisponiveis.Add(Recusa(posicao, ParecerDaInscricaoErrorCodes.InscricaoNaoDisponivel, "A inscrição não está disponível para este parecer."));
        else outras.Add(new(Campo(posicao), erro.Error));
    }

    private static bool EhIndisponivel(string codigo) => codigo is InscricaoErrorCodes.NaoEncontrada or InscricaoErrorCodes.NaoEnviada
        or HomologacaoDasInscricoesErrorCodes.EvidenciaDaInscricaoNaoLida or HomologacaoDasInscricoesErrorCodes.EvidenciaDaEdicaoNaoLida;

    private async Task<IReadOnlyList<FieldError>> ConferirRepeticoesAsync(PedidoDaDecisao pedido, IReadOnlyList<InscricaoDoPedido> disponiveis,
        IReadOnlyDictionary<Guid, DecisaoVigenteDaInscricao> vigentes, IReadOnlyList<FieldError> indisponiveis, CancellationToken ct)
    {
        if (pedido.Resultado is null || pedido.MotivoId == Guid.Empty || pedido.RecusasDaDeclaracao().Any(static r => r.Field == "textoComplementar")) return [];
        HashSet<string?> campos = [.. indisponiveis.Select(static r => r.Field)];
        List<FieldError> recusas = [];
        foreach (InscricaoDoPedido item in disponiveis.Where(i => !campos.Contains(Campo(i.Posicao))))
        {
            bool repeticao = await comparacao.EhRepeticaoAsync(pedido.Resultado.Value, pedido.MotivoId, pedido.TextoParaGravar(), vigentes.GetValueOrDefault(item.Resumo.Id), ct).ConfigureAwait(false);
            if (repeticao)
                recusas.Add(Recusa(item.Posicao, ParecerDaInscricaoErrorCodes.ParecerRepetido, "A inscrição já tem este parecer, com o mesmo conteúdo."));
        }
        return recusas;
    }

    private static Guid[] Ids(IReadOnlyList<InscricaoDoPedido> inscricoes) => [.. inscricoes.Select(static i => i.Resumo.Id)];
    private static string Campo(int posicao) => $"inscricaoIds[{posicao}]";
    private static int Posicao(FieldError erro) => erro.Field is null ? -1 : int.Parse(erro.Field.AsSpan(13, erro.Field.Length - 14), System.Globalization.CultureInfo.InvariantCulture);
    private static FieldError Recusa(int posicao, string codigo, string mensagem) => new(Campo(posicao), new DomainError(codigo, mensagem));
}
