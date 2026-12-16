namespace Unifesspa.UniPlus.Selecao.Application.Services.GradeDeInscricoes;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal static class MontagemDaOfertaDistribuida
{
    internal static OfertaDistribuidaDto De(OfertaDaGrade oferta, int? numeroDeOpcoes,
        ContagensDasDistribuicoes contagens, IReadOnlyList<IdentificacaoAtualDaOferta> identificacoes)
    {
        CopiaDaOfertaDeCurso copia = oferta.Copia;
        IdentificacaoAtualDaOferta? identificacao = identificacoes.FirstOrDefault(item => item.OfertaId == oferta.OfertaCursoOrigemId);
        OfertaDeCursoCertameDto publicada = new(oferta.OfertaCursoOrigemId, copia.CursoNome, copia.CursoGrau,
            copia.UnidadeOfertanteNome, copia.CidadeDoLocalDeOferta, copia.RegimeDeTurno, copia.Turnos);
        CursoDaOfertaDto? curso = identificacao is null ? null : new(identificacao.CursoId, identificacao.CursoCodigo, copia.CursoNome, copia.CursoGrau);
        CampusDaOferta? campusAtual = identificacao?.Campus;
        CampusDaOfertaDto? campus = campusAtual is null ? null : new(campusAtual.Id, campusAtual.Sigla, campusAtual.Nome, copia.CidadeDoLocalDeOferta);
        return new(oferta.OfertaCursoOrigemId, copia.Codigo, publicada.Nome, curso, campus, copia.RegimeDeTurno,
            [.. copia.Turnos.Select(static turno => new TurnoDaOfertaDto(turno, OfertaDeCursoCertameDto.RotuloDoTurno(turno)))],
            oferta.TotalDeVagas, MontagemDasOpcoesDistribuidas.De(oferta, numeroDeOpcoes, contagens));
    }
}
