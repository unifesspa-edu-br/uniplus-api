namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>Monta a resposta de uma sessão. O que se pode fazer com ela é decidido pela própria sessão, pelas regras que recusam o pedido.</summary>
/// <param name="nomes">O nome de exibição por inscrição; sem o de alguém, a resposta não o traz.</param>
/// <param name="comAcoes">Se quem consulta pode agendar nesta banca.</param>
/// <param name="agora">O instante da consulta.</param>
internal sealed class ProjecaoDaSessao(IReadOnlyDictionary<Guid, string> nomes, bool comAcoes, DateTimeOffset agora)
{
    internal SessaoAgendadaDto Projetar(SessaoNaAgenda item, PrimeiroDiaPermitido primeiroDia) =>
        ComOsLinksInformados(item.Sessao, new()
        {
            Id = item.Sessao.Id,
            ChamadaId = item.Sessao.ChamadaId,
            VersaoDaSessao = item.Sessao.VersaoDaSessao,
            Inicio = item.Sessao.IniciaEm,
            Termino = item.Sessao.TerminaEm,
            Forma = CodigoComRotulo<FormaDaSessao>.De(item.Sessao.Forma),
            Local = item.Sessao.Local,
            PrecisaRemarcar = item.Sessao.PrecisaRemarcar(primeiroDia),
            Participantes = Participantes(item),
            Acoes = comAcoes ? Acoes(item.Sessao.Acoes(item.ConvocacoesQueJaParticiparam, primeiroDia, agora)) : null,
        });

    private static SessaoAgendadaDto ComOsLinksInformados(SessaoAgendada sessao, SessaoAgendadaDto dto) =>
        sessao.Forma == FormaDaSessao.Videoconferencia
            ? dto with { LinkDaEntrevistaInformado = sessao.LinkDaEntrevista is not null, LinkDaDiscussaoInformado = sessao.LinkDaDiscussao is not null }
            : dto;

    private ParticipanteDaSessaoDto[] Participantes(SessaoNaAgenda item) =>
        [.. item.Vigentes.OrderBy(static vigente => vigente.NumeroInscricao, StringComparer.Ordinal).ThenBy(static vigente => vigente.ParticipacaoId)
            .Select(vigente => new ParticipanteDaSessaoDto(
                vigente.ParticipacaoId, vigente.ConvocacaoId, vigente.NumeroInscricao, nomes.GetValueOrDefault(vigente.InscricaoId)))];

    private static AcoesDaSessaoDto Acoes(AcoesDaSessao acoes) =>
        new(Acao(acoes.AlterarDados), Acao(acoes.IncluirParticipantes), Acao(acoes.PassarParticipantes));

    private static AcaoDaSessaoDto Acao(AcaoDaSessao acao) => new(acao.Permitida, acao.Motivo);
}
