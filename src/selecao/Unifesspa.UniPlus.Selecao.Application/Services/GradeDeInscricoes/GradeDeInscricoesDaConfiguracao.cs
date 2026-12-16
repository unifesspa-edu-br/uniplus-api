namespace Unifesspa.UniPlus.Selecao.Application.Services.GradeDeInscricoes;

using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class GradeDeInscricoesDaConfiguracao
{
    public static GradeDeInscricoesDoProcesso De(VagasDeclaradas vagas)
    {
        ArgumentNullException.ThrowIfNull(vagas);
        return new GradeDeInscricoesDoProcesso(vagas.OpcoesDeCurso.Numero, [.. vagas.DistribuicaoVagas.Select(DaOferta)]);
    }

    private static OfertaDaGrade DaOferta(ConfiguracaoDistribuicaoVagas oferta)
    {
        CopiaDaOfertaDeCurso copia = oferta.OfertaCurso
            ?? throw new InvalidOperationException($"Oferta {oferta.OfertaCursoOrigemId} sem cópia.");
        return new OfertaDaGrade(oferta.OfertaCursoOrigemId, copia, oferta.TotalDeVagasDoEdital,
            [.. oferta.Modalidades.Select(modalidade => DaModalidade(oferta, modalidade))]);
    }

    private static ModalidadeDaGrade DaModalidade(ConfiguracaoDistribuicaoVagas oferta, ModalidadeSelecionada modalidade)
    {
        VagaOfertada linha = oferta.VagasOfertadas.FirstOrDefault(vaga =>
            string.Equals(vaga.ModalidadeCodigo, modalidade.Codigo, StringComparison.Ordinal))
            ?? throw new InvalidOperationException($"Oferta {oferta.OfertaCursoOrigemId} sem vagas para modalidade {modalidade.ModalidadeOrigemId}.");
        return new ModalidadeDaGrade(modalidade.Codigo, modalidade.Nome, linha.Quantidade);
    }
}
