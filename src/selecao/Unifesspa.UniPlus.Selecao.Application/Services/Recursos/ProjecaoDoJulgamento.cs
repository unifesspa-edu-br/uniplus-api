namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>Leva o julgamento à forma que a banca consulta, sem dado de quem recorreu nem de quem votou.</summary>
internal static class ProjecaoDoJulgamento
{
    internal static JulgamentoDeRecursoParaABancaDto ParaABanca(JulgamentoDeRecurso julgamento, CondicoesDoJulgamento condicoes,
        IReadOnlyList<MotivoDeDecisaoDoProcesso> motivosDaVersao, bool conduz, DateTimeOffset agora) => new(
        julgamento.Id,
        ProjecaoDoRecurso.Decisao(julgamento.Contestada),
        julgamento.EncaminhamentoAtual!.EncaminhadoEm,
        condicoes.FimDoPrazo,
        CodigoComRotulo<SituacaoDoJulgamento>.De(julgamento.SituacaoEm(condicoes.FimDoPrazo, agora)),
        julgamento.PropostaAtual is { } proposta ? Proposta(proposta) : null,
        Participacao(condicoes.Atuacao is { } pessoa ? julgamento.ParticipacaoDe(pessoa) : null,
            // Onde uma só pessoa decide, a permissão não basta: o recurso precisa estar com quem consulta.
            conduz && (condicoes.Atuacao is not { UmaSoPessoaDecide: true } sozinha || julgamento.EstaCom(sozinha))),
        condicoes.Atuacao is { } atuacao ? [.. julgamento.VotosPorFuncao(atuacao).Select(Votos)] : [],
        condicoes.Atuacao is { UmaSoPessoaDecide: true },
        [.. julgamento.MotivosAceitos(motivosDaVersao).OrderBy(static motivo => motivo.Sentido)
            .ThenBy(static motivo => motivo.Descricao, StringComparer.Ordinal).Select(Motivo)],
        condicoes.Atuacao is { UmaSoPessoaDecide: true } quemConsulta ? Atribuicao(julgamento, quemConsulta) : null);

    private static AtribuicaoNoJulgamentoDto Atribuicao(JulgamentoDeRecurso julgamento, AtuacaoNoJulgamento atuacao) =>
        new(julgamento.AtribuicaoVigente?.Id,
            CodigoComRotulo<SituacaoDaAtribuicaoDoRecurso>.De(julgamento.AtribuicaoVigente is null
                ? SituacaoDaAtribuicaoDoRecurso.Livre
                : julgamento.EstaCom(atuacao) ? SituacaoDaAtribuicaoDoRecurso.ComQuemConsulta : SituacaoDaAtribuicaoDoRecurso.ComOutraPessoa),
            julgamento.PodeAssumir(atuacao));

    private static PropostaDoJulgamentoDto Proposta(PropostaDoJulgamento proposta) =>
        new(proposta.Id, proposta.Numero, proposta.RegistradaEm, proposta.ItemMelhora, Codigo(proposta.Votacao?.SentidoApurado));

    private static ParticipacaoNoJulgamentoDto Participacao(ParticipacaoNaVotacao? participacao, bool conduz) =>
        new(Codigo(participacao?.Funcao), Codigo(participacao?.Voto), participacao?.PodeVotar ?? false, conduz);

    private static VotosDaFuncaoDto Votos(VotosDaFuncao votos) =>
        new(CodigoComRotulo<FuncaoNaBanca>.De(votos.Funcao), votos.Registrados, votos.Faltam);

    private static MotivoAceitoNoJulgamentoDto Motivo(MotivoDeDecisaoDoProcesso motivo) =>
        new(motivo.MotivoDeDecisaoOrigemId, motivo.Descricao, CodigoComRotulo<SentidoDoMotivo>.De(motivo.Sentido));

    private static CodigoComRotulo<T>? Codigo<T>(T? valor)
        where T : struct, Enum => valor is { } informado ? CodigoComRotulo<T>.De(informado) : null;
}
