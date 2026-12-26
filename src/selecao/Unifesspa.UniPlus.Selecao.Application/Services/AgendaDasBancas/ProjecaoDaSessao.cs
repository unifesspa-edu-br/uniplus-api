namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>Monta a resposta de uma sessão. O que se pode fazer com ela é decidido pela própria sessão, pelas regras que recusam o pedido.</summary>
/// <param name="nomes">O nome de exibição por inscrição; sem o de alguém, a resposta não o traz.</param>
/// <param name="numeros">O número de cada inscrição.</param>
/// <param name="quemAge">O acesso de quem pode agendar nesta banca, que diz se também a conduz; nulo quando a resposta não traz ações.</param>
/// <param name="agora">O instante da consulta.</param>
internal sealed class ProjecaoDaSessao(IReadOnlyDictionary<Guid, string> nomes, IReadOnlyDictionary<Guid, string> numeros, AcessoAAgendaDasBancas? quemAge, DateTimeOffset agora)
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
            Acoes = quemAge is null ? null : Acoes(item, primeiroDia, quemAge.PelaConducao),
        });

    private static SessaoAgendadaDto ComOsLinksInformados(SessaoAgendada sessao, SessaoAgendadaDto dto) =>
        sessao.Forma == FormaDaSessao.Videoconferencia
            ? dto with { LinkDaEntrevistaInformado = sessao.LinkDaEntrevista is not null, LinkDaDiscussaoInformado = sessao.LinkDaDiscussao is not null }
            : dto;

    private ParticipanteDaSessaoDto[] Participantes(SessaoNaAgenda item) =>
        [.. item.Vigentes.OrderBy(vigente => numeros[vigente.InscricaoId], StringComparer.Ordinal).ThenBy(static vigente => vigente.ParticipacaoId)
            .Select(vigente => new ParticipanteDaSessaoDto(
                vigente.ParticipacaoId, vigente.ConvocacaoId, numeros[vigente.InscricaoId], nomes.GetValueOrDefault(vigente.InscricaoId)))];

    private AcoesDaSessaoDto Acoes(SessaoNaAgenda item, PrimeiroDiaPermitido primeiroDia, bool pelaConducao)
    {
        AcoesDaSessao acoes = item.Sessao.Acoes(item.ConvocacoesQueJaParticiparam, primeiroDia, agora);
        AcoesDaSessaoDto dto = new(Acao(acoes.AlterarDados), Acao(acoes.IncluirParticipantes), Acao(acoes.PassarParticipantes));
        return pelaConducao && item.Sessao.Forma == FormaDaSessao.Videoconferencia
            ? ComOsLinksAInformar(dto, item.Sessao.RecusasParaInformarLinks())
            : dto;
    }

    private static AcoesDaSessaoDto ComOsLinksAInformar(AcoesDaSessaoDto dto, RecusasDosLinks recusas) =>
        dto with { InformarLinkDaEntrevista = Acao(recusas.Entrevista), InformarLinkDaDiscussao = Acao(recusas.Discussao) };

    private static AcaoDaSessaoDto Acao(AcaoDaSessao acao) => new(acao.Permitida, acao.Motivo);

    private static AcaoDaSessaoDto Acao(DomainError? recusa) => new(recusa is null, recusa?.Message);
}
