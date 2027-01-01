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
    private readonly IReadOnlyDictionary<Guid, SituacaoParaRemarcar>? _paraRemarcar =
        leituras.Encerrada ? null : leituras.Pessoas.ParaRemarcar;

    internal SessaoAgendadaDto Projetar(SessaoNaAgenda item) =>
        ComAsSalas(item.Sessao, ComOsLinksInformados(item.Sessao, Montar(item, leituras.PrimeirosDias[item.Sessao.ChamadaId])));

    private SessaoAgendadaDto Montar(SessaoNaAgenda item, PrimeiroDiaPermitido primeiroDia) =>
        ComORegistroDaBanca(item, primeiroDia, new()
        {
            Id = item.Sessao.Id,
            ChamadaId = item.Sessao.ChamadaId,
            VersaoDaSessao = item.Sessao.VersaoDaSessao,
            MarcadaPeloSistema = item.Sessao.MarcadaPeloSistema,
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

    private SessaoAgendadaDto ComAsSalas(SessaoAgendada sessao, SessaoAgendadaDto dto) =>
        leituras.IntegracaoLigada && sessao.Forma == FormaDaSessao.Videoconferencia && sessao.Salas is { } salas
            ? dto with
            {
                SalaDaEntrevista = CodigoComRotulo<SituacaoDaSala>.De(salas.Entrevista.Situacao),
                SalaDaDiscussao = CodigoComRotulo<SituacaoDaSala>.De(salas.Discussao.Situacao),
                ConvitesDaEntrevista = Convites(salas.Entrevista),
                ConvitesDaDiscussao = Convites(salas.Discussao),
            }
            : dto;

    private static CodigoComRotulo<SituacaoDosConvites>? Convites(SalaDaSessao sala) =>
        sala.Situacao == SituacaoDaSala.Pronta ? CodigoComRotulo<SituacaoDosConvites>.De(sala.Convites) : null;

    private IEnumerable<ParticipanteDaSessaoDto> Participantes(SessaoNaAgenda item) =>
        item.Vigentes.OrderBy(vigente => leituras.Pessoas.Numeros[vigente.InscricaoId], StringComparer.Ordinal).ThenBy(static vigente => vigente.ParticipacaoId)
            .Select(vigente => new ParticipanteDaSessaoDto(
                vigente.ParticipacaoId, vigente.ConvocacaoId, leituras.Pessoas.Numeros[vigente.InscricaoId], leituras.Pessoas.Nomes.GetValueOrDefault(vigente.InscricaoId))
            {
                Curso = leituras.Pessoas.Ofertas.GetValueOrDefault(vigente.ConvocacaoId)?.Curso,
                CidadeDoLocalDeOferta = leituras.Pessoas.Ofertas.GetValueOrDefault(vigente.ConvocacaoId)?.Cidade,
                Modalidade = leituras.Pessoas.Ofertas.GetValueOrDefault(vigente.ConvocacaoId)?.Modalidade,
                Deficiencias = leituras.Pessoas.Ofertas.GetValueOrDefault(vigente.ConvocacaoId)?.Deficiencias,
                Gmail = leituras.Pessoas.Gmails.GetValueOrDefault(vigente.ConvocacaoId)?.Endereco,
                GmailConfirmado = leituras.Pessoas.Gmails.GetValueOrDefault(vigente.ConvocacaoId)?.Confirmado,
                Presenca = leituras.Pessoas.Presencas?.PorParticipacao.GetValueOrDefault(vigente.ParticipacaoId),
                Remarcar = _paraRemarcar is null
                    ? null : DeRemarcar(item.Sessao.RemarcarPessoa(_paraRemarcar.GetValueOrDefault(vigente.ParticipacaoId), leituras.Agora)),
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
        if (_paraRemarcar is null) return null;
        AcoesDaSessaoDto dto = AcoesDeAgendamento(item, primeiroDia);
        if (!leituras.PelaConducao || item.Sessao.Forma != FormaDaSessao.Videoconferencia) return dto;
        dto = ComOsLinksAInformar(dto, item.Sessao.RecusasParaInformarLinks(leituras.IntegracaoLigada));
        return leituras.IntegracaoLigada && item.Sessao.Salas?.PodeTentarDeNovo == true
            ? dto with { TentarSalasDeNovo = new(true, null) } : dto;
    }

    private AcoesDaSessaoDto AcoesDeAgendamento(SessaoNaAgenda item, PrimeiroDiaPermitido primeiroDia)
    {
        SituacaoParaRemarcar daSessao = item.Vigentes
            .Select(vigente => _paraRemarcar!.GetValueOrDefault(vigente.ParticipacaoId)).DefaultIfEmpty().Max();
        AcoesDaSessao acoes = item.Sessao.Acoes(item.ConvocacoesQueJaParticiparam, primeiroDia, daSessao, leituras.Agora);
        return new(Acao(acoes.AlterarDados), DeRemarcar(acoes.AlterarHorario), Acao(acoes.IncluirParticipantes), Acao(acoes.PassarParticipantes));
    }

    private static AcoesDaSessaoDto ComOsLinksAInformar(AcoesDaSessaoDto dto, RecusasDosLinks recusas) =>
        dto with { InformarLinkDaEntrevista = Acao(recusas.Entrevista), InformarLinkDaDiscussao = Acao(recusas.Discussao) };

    private static AcaoDaSessaoDto Acao(AcaoDaSessao acao) => new(acao.Permitida, acao.Motivo);

    private static AcaoDaSessaoDto Acao(DomainError? recusa) => new(recusa is null, recusa?.Message);

    private static AcaoDeRemarcarDto DeRemarcar(AcaoDaSessao acao) => new(acao.Permitida, acao.Motivo, acao.ExigeMotivoDaRemarcacao);
}
