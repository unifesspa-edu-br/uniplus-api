namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;

internal static class OfertaDaConvocacao
{
    internal static CopiaDaOfertaDeCurso Obter(ConfiguracaoVigente versao, ConvocacaoView convocacao) =>
        versao.Configuracao.Vagas.DistribuicaoVagas
            .First(distribuicao => distribuicao.OfertaCursoOrigemId == convocacao.GrupoDeVagasDeOrigem.OfertaCursoId).OfertaCurso
        ?? throw new InvalidOperationException("A oferta da convocação não consta na versão da chamada.");
}
