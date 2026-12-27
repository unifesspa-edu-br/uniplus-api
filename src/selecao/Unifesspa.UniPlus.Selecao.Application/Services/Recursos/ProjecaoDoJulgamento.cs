namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>Leva o julgamento à forma que a banca consulta, sem dado de quem votou.</summary>
internal static class ProjecaoDoJulgamento
{
    internal static JulgamentoDeRecursoParaABancaDto ParaABanca(JulgamentoDeRecurso julgamento, QuemRecorreu quem,
        CondicoesDoJulgamento condicoes, MotivosDaDecisao motivos, bool conduz, DateTimeOffset agora) => new(
        julgamento.Id,
        quem.NumeroInscricao,
        quem.Nome,
        quem.AnaliseContestada,
        ProjecaoDoRecurso.Decisao(julgamento.Contestada),
        julgamento.EncaminhamentoAtual!.EncaminhadoEm,
        condicoes.Inicio.FimDoPrazo,
        CodigoComRotulo<SituacaoDoJulgamento>.De(julgamento.SituacaoEm(condicoes.Inicio, agora)),
        julgamento.PropostaAtual is { } proposta ? Proposta(proposta) : null,
        Participacao(julgamento, condicoes.Atuacao, conduz),
        Votacao(julgamento, condicoes.Atuacao),
        condicoes.Atuacao is { UmaSoPessoaDecide: true },
        [.. julgamento.MotivosAceitos(motivos).OrderBy(static motivo => motivo.Sentido)
            .ThenBy(static motivo => motivo.Descricao, StringComparer.Ordinal).Select(Motivo)],
        condicoes.Atuacao is { UmaSoPessoaDecide: true } quemConsulta ? Atribuicao(julgamento, quemConsulta) : null);

    private static AtribuicaoNoJulgamentoDto Atribuicao(JulgamentoDeRecurso julgamento, AtuacaoNoJulgamento atuacao) =>
        new(julgamento.AtribuicaoVigente?.Id,
            CodigoComRotulo<SituacaoDaAtribuicaoDoRecurso>.De(julgamento.SituacaoDaAtribuicaoPara(atuacao.DesignacaoDeQuemAtuaId, atuacao.NaVotacao.Lugares)),
            julgamento.PodeAssumir(atuacao));

    private static PropostaDoJulgamentoDto Proposta(PropostaDoJulgamento proposta) =>
        new(proposta.Id, proposta.Numero, proposta.RegistradaEm, proposta.ItemMelhora)
        {
            Notas = [.. proposta.Notas.Select(static nota => new NotaDaPropostaDto(
                nota.EdicaoCodigo, nota.AreaCodigo, nota.Nota, CodigoComRotulo<SituacaoDaProvaNoEnem>.De(nota.Situacao)))],
        };

    private static ParticipacaoNoJulgamentoDto Participacao(JulgamentoDeRecurso julgamento, AtuacaoNoJulgamento? atuacao, bool permitido)
    {
        ParticipacaoNaVotacao? minha = atuacao is null ? null : julgamento.ParticipacaoDe(atuacao);
        // Onde uma só pessoa decide, a permissão não basta: o recurso precisa estar com quem consulta.
        bool conduz = permitido && (atuacao is not { UmaSoPessoaDecide: true } || julgamento.EstaCom(atuacao));
        ImpedimentoDoAtoDto[]? impedimentos = conduz ? ImpedimentosDoEncerramento(julgamento, atuacao) : null;
        return new(Codigo(minha?.Funcao), Codigo(minha?.Voto), minha?.PodeVotar ?? false, conduz, impedimentos is { Length: 0 })
        { ImpedimentosDoEncerramento = impedimentos };
    }

    // Só há o que encerrar onde a banca vota.
    private static ImpedimentoDoAtoDto[]? ImpedimentosDoEncerramento(JulgamentoDeRecurso julgamento, AtuacaoNoJulgamento? atuacao) =>
        atuacao is { UmaSoPessoaDecide: false }
            ? [.. julgamento.ImpedimentosDoEncerramento(atuacao).Select(Impedimento)]
            : null;

    private static ImpedimentoDoAtoDto Impedimento(FieldError recusa) => new(recusa.Error.Code, recusa.Error.Message);

    private static VotacaoNoJulgamentoDto? Votacao(JulgamentoDeRecurso julgamento, AtuacaoNoJulgamento? atuacao) =>
        atuacao is not null && julgamento.AndamentoPara(atuacao) is { } andamento
            ? new(andamento.VotosNecessarios, andamento.VotosRegistrados, andamento.Faltam, andamento.EncerraSozinha,
                andamento.Encerrada is { } encerrada ? Placar(encerrada) : null)
            { Desempate = Codigo(atuacao.NaVotacao.Regra.Desempate) }
            : null;

    private static PlacarDoJulgamentoDto Placar(VotacaoDoJulgamento votacao) => new(
        CodigoComRotulo<SentidoDoMotivo>.De(votacao.SentidoApurado), votacao.Favoraveis, votacao.Desfavoraveis);

    private static MotivoAceitoNoJulgamentoDto Motivo(MotivoDeDecisaoDoProcesso motivo) =>
        new(motivo.MotivoDeDecisaoOrigemId, motivo.Descricao, CodigoComRotulo<SentidoDoMotivo>.De(motivo.Sentido));

    private static CodigoComRotulo<T>? Codigo<T>(T? valor)
        where T : struct, Enum => valor is { } informado ? CodigoComRotulo<T>.De(informado) : null;
}
