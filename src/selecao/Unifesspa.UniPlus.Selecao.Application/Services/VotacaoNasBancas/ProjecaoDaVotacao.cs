namespace Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>
/// Monta a votação para quem a consulta. O voto é sigiloso: cada pessoa vê só o próprio. Depois da votação que decide o cadastro, o
/// placar vai a quem lê a votação, e as observações dos votos, a quem conduz a banca.
/// </summary>
internal static class ProjecaoDaVotacao
{
    internal static VotacaoDaAvaliacaoDto Projetar(VotacaoConsultada consultada) =>
        consultada.Votacoes.PlacarEObservacoesDaDecisao() is { } decisao
            ? ComADecisao(consultada, decisao)
            : SemADecisao(consultada);

    private static VotacaoDaAvaliacaoDto ComADecisao(VotacaoConsultada consultada, PlacarEObservacoes decisao) =>
        SemADecisao(consultada) with
        {
            Apuracao = Apuracao(decisao),
            Observacoes = consultada.Avaliacao.Leitor.Conduz ? new(decisao.Favoraveis, decisao.Desfavoraveis) : null,
        };

    private static VotacaoDaAvaliacaoDto SemADecisao(VotacaoConsultada consultada)
    {
        VotacoesDaAvaliacao votacoes = consultada.Votacoes;
        return new()
        {
            NumeroDaVotacao = votacoes.NumeroAtual,
            Situacao = Situacao(consultada),
            VotacaoAnteriorSemDecisao = votacoes.NumeroAtual > 1 ? votacoes.NumeroAtual - 1 : null,
            EncerraSozinha = consultada.Avaliacao.Regra.Encerramento == EncerramentoDaVotacao.TodosOsTitulares,
            VotosNecessarios = consultada.Avaliacao.Regra.Quorum!.Value,
            VotosRegistrados = votacoes.VotosRegistrados,
            Faltam = votacoes.Faltam(consultada.Avaliacao.Regra),
            Lugares = Lugares(consultada),
            MinhaParticipacao = ParticipacaoNaConsultaDaVotacao.De(consultada),
        };
    }

    private static CodigoComRotulo<SituacaoDaVotacao> Situacao(VotacaoConsultada consultada) => CodigoComRotulo<SituacaoDaVotacao>.De(
        consultada.Votacoes.SituacaoCom(consultada.Avaliacao.Avaliacao.ParecerVigenteId is not null));

    // Os lugares saem da composição da banca, iguais qualquer que seja o voto já dado.
    private static LugarNaVotacaoDto[] Lugares(VotacaoConsultada consultada)
    {
        Dictionary<Guid, DesignacaoNaBanca> designacoes =
            consultada.Composicao.Designacoes.ToDictionary(static designacao => designacao.Id);
        return
        [
            .. consultada.Atuacao.Lugares.ComQuemVote
                .OrderBy(static lugar => lugar.FuncaoDoVoto).ThenBy(static lugar => lugar.LugarId)
                .Select(lugar => new LugarNaVotacaoDto(
                    lugar.LugarId,
                    CodigoComRotulo<FuncaoNaBanca>.De(lugar.FuncaoDoVoto),
                    lugar.DesignacaoDeQuemVotaId == consultada.Avaliacao.Leitor.DesignacaoId,
                    designacoes[lugar.DesignacaoDeQuemVotaId].Pessoa.Nome)),
        ];
    }

    private static ApuracaoDaVotacaoDto Apuracao(PlacarEObservacoes decisao) => new(
        CodigoComRotulo<SentidoDoMotivo>.De(decisao.Placar.Sentido),
        CodigoComRotulo<FormaDoResultado>.De(decisao.Forma),
        decisao.Placar.Favoraveis,
        decisao.Placar.Desfavoraveis);
}
