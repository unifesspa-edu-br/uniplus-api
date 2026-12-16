namespace Unifesspa.UniPlus.Selecao.Application.Services.GradeDeInscricoes;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal static class MontagemDasOpcoesDistribuidas
{
    internal static IReadOnlyList<OpcaoDistribuidaDto> De(OfertaDaGrade oferta, int? numero, ContagensDasDistribuicoes contagens) =>
        numero is null ? [] : [.. Enumerable.Range(1, Math.Min(numero.Value, 2)).Select(ordem => DaOpcao(oferta, ordem, contagens))];

    private static OpcaoDistribuidaDto DaOpcao(OfertaDaGrade oferta, int ordem, ContagensDasDistribuicoes contagens)
    {
        ContagemDaOpcaoDaOferta? contagem = contagens.Opcoes.FirstOrDefault(item => item.OfertaCursoId == oferta.OfertaCursoOrigemId && item.Ordem == ordem);
        long inscricoes = contagem?.Inscricoes ?? 0;
        return new(ordem, inscricoes, contagem?.SemModalidadeApurada ?? 0, oferta.TotalDeVagas,
            CandidatosPorVaga.De(inscricoes, oferta.TotalDeVagas),
            [.. oferta.Modalidades.Select(modalidade => DaModalidade(modalidade, contagem))]);
    }

    private static ModalidadeDistribuidaDto DaModalidade(ModalidadeDaGrade modalidade, ContagemDaOpcaoDaOferta? contagem)
    {
        long inscricoes = contagem?.Modalidades.FirstOrDefault(item => item.Codigo == modalidade.Codigo)?.Inscricoes ?? 0;
        return new(modalidade.Codigo, modalidade.Nome, inscricoes, modalidade.Vagas, CandidatosPorVaga.De(inscricoes, modalidade.Vagas));
    }
}
