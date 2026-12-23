namespace Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;

using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Junta o resultado à oferta da versão lida. Curso ou modalidade do resultado que a versão não tem é erro de programa,
/// porque a retificação preserva ofertas e modalidades (ADR-0175).
/// </summary>
internal static class CursosDaProposta
{
    public static IReadOnlyList<CursoDaProposta> De(
        IReadOnlyList<OfertaNaVersaoVigente> ofertas, ClassificacaoDefinitiva classificacao)
    {
        ILookup<Guid, ClassificadoParaAVaga> classificados = classificacao.ClassificadosNasVagas
            .ToLookup(static classificado => classificado.OfertaCursoId);
        CursoDaProposta[] cursos = [.. classificacao.Vagas
            .Select(vagas => Curso(Oferta(ofertas, vagas.OfertaCursoId), vagas, classificados[vagas.OfertaCursoId]))
            .OrderBy(static curso => curso.Oferta.Codigo, StringComparer.Ordinal)
            .ThenBy(static curso => curso.OfertaCursoId)];

        // Quem tem vaga num curso sem quadro no resultado ficaria fora da lista sem ninguém notar.
        return cursos.Sum(static curso => curso.Convocados.Count) == classificacao.ClassificadosNasVagas.Count
            ? cursos
            : throw new InvalidOperationException("Há classificado em curso que o resultado não traz entre as vagas.");
    }

    private static OfertaNaVersaoVigente Oferta(IReadOnlyList<OfertaNaVersaoVigente> ofertas, Guid ofertaCursoId) =>
        ofertas.Single(oferta => oferta.OfertaCursoId == ofertaCursoId);

    private static CursoDaProposta Curso(
        OfertaNaVersaoVigente oferta, VagasDoCurso vagas, IEnumerable<ClassificadoParaAVaga> classificados) => new(
        oferta.OfertaCursoId,
        oferta.Oferta,
        vagas.Ofertadas,
        vagas.SemCandidato,
        [.. classificados
            .OrderBy(static classificado => classificado.OrdemDoPreenchimento)
            .ThenBy(static classificado => classificado.InscricaoId)
            .Select(classificado => Convocado(oferta, classificado))]);

    // O grupo da convocação é a modalidade pela qual a pessoa ocupou a vaga, não a da vaga no quadro.
    private static ConvocadoNaProposta Convocado(OfertaNaVersaoVigente oferta, ClassificadoParaAVaga classificado)
    {
        ModalidadeNaOferta modalidade = oferta.Modalidades.Single(
            item => string.Equals(item.Codigo, classificado.ModalidadeUtilizada, StringComparison.Ordinal));

        // O resultado só traz quem ocupa vaga; o cadastro de reserva depende da lista de espera.
        return new ConvocadoNaProposta(
            classificado.InscricaoId,
            classificado.OrdemDoPreenchimento,
            new GrupoDeVagasDeOrigem(
                oferta.OfertaCursoId, oferta.Oferta, new ModalidadeDaConvocacao(modalidade.Codigo, modalidade.Nome)),
            TipoDaConvocacao.Vaga,
            classificado.ModalidadeDaVaga,
            classificado.Desempenho);
    }
}
