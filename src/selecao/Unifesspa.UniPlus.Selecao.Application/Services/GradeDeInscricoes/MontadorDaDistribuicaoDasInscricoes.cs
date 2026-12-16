namespace Unifesspa.UniPlus.Selecao.Application.Services.GradeDeInscricoes;

using System.Globalization;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal static class MontadorDaDistribuicaoDasInscricoes
{
    internal static DistribuicoesDoProcessoDto Montar(
        GradeDeInscricoesDoProcesso grade, ContagensDasDistribuicoes contagens,
        IReadOnlyList<IdentificacaoAtualDaOferta> identificacoes, Guid processoSeletivoId, DateTimeOffset consultadoEm)
    {
        ConferenciaDasDistribuicoes.Conferir(grade, contagens);
        StringComparer comparador = StringComparer.Create(new CultureInfo("pt-BR"), ignoreCase: true);
        List<OfertaDistribuidaDto> ofertas = [.. grade.Ofertas
            .Select(oferta => MontagemDaOfertaDistribuida.De(oferta, grade.NumeroDeOpcoesDeCurso, contagens, identificacoes))
            .OrderBy(static oferta => oferta.Nome, comparador).ThenBy(static oferta => oferta.OfertaCursoId)];
        return new(processoSeletivoId, consultadoEm, ofertas, null!);
    }
}
