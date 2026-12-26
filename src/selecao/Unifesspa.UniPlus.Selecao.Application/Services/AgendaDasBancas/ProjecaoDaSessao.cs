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
internal sealed class ProjecaoDaSessao(LeiturasDaPagina leituras)
{
    // Nulas para quem não pode agendar e na banca encerrada.
    private readonly IReadOnlySet<Guid>? _impedidas = leituras.Encerrada ? null : leituras.Pessoas.ImpedidasDeRemarcar;

    internal SessaoAgendadaDto Projetar(SessaoNaAgenda item) =>
        ComOsLinksInformados(item.Sessao, Montar(item, leituras.PrimeirosDias[item.Sessao.ChamadaId]));

    private SessaoAgendadaDto Montar(SessaoNaAgenda item, PrimeiroDiaPermitido primeiroDia) =>
        ComORegistroDaBanca(item, primeiroDia, new()
        {
            Id = item.Sessao.Id,
            ChamadaId = item.Sessao.ChamadaId,
            VersaoDaSessao = item.Sessao.VersaoDaSessao,
            Inicio = item.Sessao.IniciaEm,
            Termino = item.Sessao.TerminaEm,
            Forma = CodigoComRotulo<FormaDaSessao>.De(item.Sessao.Forma),
            Local = item.Sessao.Local,
            PrecisaRemarcar = item.Sessao.PrecisaRemarcar(primeiroDia),
            Participantes = [.. Participantes(item)],
            Acoes = Acoes(item, primeiroDia),
            ToleranciaDeAtrasoDaPessoaCandidataEmMinutos = leituras.Tolerancias[LeiturasDaPagina.Marcada(item.Sessao)],
        });

    private static SessaoAgendadaDto ComOsLinksInformados(SessaoAgendada sessao, SessaoAgendadaDto dto) =>
        sessao.Forma == FormaDaSessao.Videoconferencia
            ? dto with { LinkDaEntrevistaInformado = sessao.LinkDaEntrevista is not null, LinkDaDiscussaoInformado = sessao.LinkDaDiscussao is not null }
            : dto;

    private IEnumerable<ParticipanteDaSessaoDto> Participantes(SessaoNaAgenda item) =>
        item.Vigentes.OrderBy(vigente => leituras.Pessoas.Numeros[vigente.InscricaoId], StringComparer.Ordinal).ThenBy(static vigente => vigente.ParticipacaoId)
            .Select(vigente => new ParticipanteDaSessaoDto(
                vigente.ParticipacaoId, vigente.ConvocacaoId, leituras.Pessoas.Numeros[vigente.InscricaoId], leituras.Pessoas.Nomes.GetValueOrDefault(vigente.InscricaoId))
            {
                Presenca = leituras.Pessoas.Presencas?.PorParticipacao.GetValueOrDefault(vigente.ParticipacaoId),
                Remarcar = _impedidas is null
                    ? null : Acao(item.Sessao.RemarcarPessoa(_impedidas.Contains(vigente.ParticipacaoId), leituras.Agora)),
            });

    // Só para quem conduz a banca, e não na banca encerrada.
    private SessaoAgendadaDto ComORegistroDaBanca(SessaoNaAgenda item, PrimeiroDiaPermitido primeiroDia, SessaoAgendadaDto dto)
    {
        if (leituras is not { Encerrada: false, Pessoas.Presencas: { } presencas })
        {
            return dto;
        }

        SituacaoDaSessaoNoRegistro situacao = new(presencas.ChamadasComResultado.Contains(item.Sessao.ChamadaId), primeiroDia,
            item.Vigentes.Any(vigente => presencas.PorParticipacao.ContainsKey(vigente.ParticipacaoId)));
        return dto with
        {
            RegistrarPresenca = Acao(item.Sessao.RegistrarPresenca(situacao, leituras.Agora)),
            RegistrarFalta = Acao(item.Sessao.RegistrarFalta(situacao, dto.ToleranciaDeAtrasoDaPessoaCandidataEmMinutos, leituras.Agora)),
        };
    }

    private AcoesDaSessaoDto? Acoes(SessaoNaAgenda item, PrimeiroDiaPermitido primeiroDia)
    {
        if (_impedidas is null)
        {
            return null;
        }

        bool haFaltaVigente = item.Vigentes.Any(vigente => _impedidas.Contains(vigente.ParticipacaoId));
        AcoesDaSessao acoes = item.Sessao.Acoes(item.ConvocacoesQueJaParticiparam, primeiroDia, haFaltaVigente, leituras.Agora);
        AcoesDaSessaoDto dto = new(Acao(acoes.AlterarDados), Acao(acoes.IncluirParticipantes), Acao(acoes.PassarParticipantes));
        return leituras.PelaConducao && item.Sessao.Forma == FormaDaSessao.Videoconferencia
            ? ComOsLinksAInformar(dto, item.Sessao.RecusasParaInformarLinks()) : dto;
    }

    private static AcoesDaSessaoDto ComOsLinksAInformar(AcoesDaSessaoDto dto, RecusasDosLinks recusas) =>
        dto with { InformarLinkDaEntrevista = Acao(recusas.Entrevista), InformarLinkDaDiscussao = Acao(recusas.Discussao) };

    private static AcaoDaSessaoDto Acao(AcaoDaSessao acao) => new(acao.Permitida, acao.Motivo);

    private static AcaoDaSessaoDto Acao(DomainError? recusa) => new(recusa is null, recusa?.Message);
}
