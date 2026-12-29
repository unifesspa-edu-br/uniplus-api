namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>A presença ou a falta que vale, com o que a banca já analisou, para compor as consultas. Nada se decifra.</summary>
internal static class RegistrosDaBanca
{
    /// <summary>Os registros das participações informadas pelo identificador.</summary>
    internal static IQueryable<AgendaDasBancasRepository.ParticipacaoComPresenca> DasParticipacoes(
        UniPlusDbContext contexto, IReadOnlyCollection<Guid> participacaoIds) =>
        De(contexto, contexto.ParticipantesDaSessao.Where(participante => participacaoIds.Contains(participante.Id)));

    /// <summary>Uma linha por participação informada que tem presença ou falta que vale.</summary>
    internal static IQueryable<AgendaDasBancasRepository.ParticipacaoComPresenca> De(UniPlusDbContext contexto, IQueryable<ParticipanteDaSessao> participacoes)
    {
        IQueryable<PresencaNaSessao> vigentes = PresencasVigentes.Todas(contexto);
        IQueryable<Guid> comVoto = AvaliacoesComVoto(contexto);
        IQueryable<Guid> comParecer = AvaliacoesComParecer(contexto);
        return from participante in participacoes
               join presenca in vigentes on participante.Id equals presenca.ParticipacaoId
               orderby participante.Id
               select new AgendaDasBancasRepository.ParticipacaoComPresenca(participante.Id, null, presenca,
                   comVoto.Contains(participante.AvaliacaoId), comParecer.Contains(participante.AvaliacaoId));
    }

    /// <summary>As avaliações com voto que vale.</summary>
    internal static IQueryable<Guid> AvaliacoesComVoto(UniPlusDbContext contexto) =>
        VotosVigentes.Todos(contexto).Select(voto => voto.AvaliacaoId);

    /// <summary>As avaliações com parecer que vale.</summary>
    internal static IQueryable<Guid> AvaliacoesComParecer(UniPlusDbContext contexto) =>
        contexto.AvaliacoesDaConvocacao.Where(avaliacao => avaliacao.ParecerVigenteId != null).Select(avaliacao => avaliacao.Id);
}
