namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Monta a lista de espera de uma oferta: quem não foi classificado aparece em cada modalidade em que concorre, com a colocação dele em
/// cada uma. Em cada modalidade, quem tem o curso como 1ª opção vem antes de quem o tem como 2ª.
/// </summary>
public static class ListaDeEsperaDaOferta
{
    /// <param name="ordem">A ordem de quem tem esta oferta como 1ª ou como 2ª opção e não foi eliminado nela.</param>
    /// <param name="classificados">Quem tem vaga em qualquer oferta do processo, e não só nesta.</param>
    /// <param name="modalidadesPorInscricao">As modalidades desta oferta em que cada pessoa da ordem concorre.</param>
    /// <param name="opcoesPorInscricao">As opções de curso de cada pessoa da ordem.</param>
    /// <exception cref="InvalidOperationException">
    /// A versão publicada não declara o preenchimento das vagas ou não corresponde à oferta, ou uma pessoa da ordem não tem as
    /// modalidades ou as opções de curso desta oferta.
    /// </exception>
    public static ResultadoDaListaDeEspera Montar(
        VagasDeclaradas vagas,
        Guid ofertaCursoOrigemId,
        OrdemCalculada ordem,
        IReadOnlySet<Guid> classificados,
        IReadOnlyDictionary<Guid, IReadOnlySet<string>> modalidadesPorInscricao,
        IReadOnlyDictionary<Guid, OpcoesDeCursoDaInscricao> opcoesPorInscricao)
    {
        ArgumentNullException.ThrowIfNull(vagas);
        ArgumentNullException.ThrowIfNull(ordem);
        ArgumentNullException.ThrowIfNull(classificados);
        ArgumentNullException.ThrowIfNull(modalidadesPorInscricao);
        ArgumentNullException.ThrowIfNull(opcoesPorInscricao);

        IReadOnlyList<ModalidadeAOcupar> modalidades = ModalidadesDaOferta.NaOrdemDeOcupacao(vagas, PreenchimentoDe(vagas), ofertaCursoOrigemId);
        ModalidadesDaOferta.ExigirNasPessoas(modalidades, ordem.Posicoes.Select(static posicao => posicao.InscricaoId), modalidadesPorInscricao);
        ExigirOpcoesDeCurso(ordem, ofertaCursoOrigemId, opcoesPorInscricao);
        return Montar(modalidades, ofertaCursoOrigemId, SemVaga(ordem, classificados), modalidadesPorInscricao, opcoesPorInscricao);
    }

    private static ResultadoDaListaDeEspera Montar(
        IReadOnlyList<ModalidadeAOcupar> modalidades,
        Guid oferta,
        IReadOnlyList<PosicaoNaOrdem> semVaga,
        IReadOnlyDictionary<Guid, IReadOnlySet<string>> modalidadesPorInscricao,
        IReadOnlyDictionary<Guid, OpcoesDeCursoDaInscricao> opcoesPorInscricao)
    {
        ILookup<Guid?, PosicaoNaOrdem> porCurso = semVaga.ToLookup(posicao => CursoDaListaDeEspera.De(opcoesPorInscricao[posicao.InscricaoId]));
        HashSet<Guid> dePrimeiraOpcao = [.. porCurso[oferta].Select(static posicao => posicao.InscricaoId).Where(pessoa => opcoesPorInscricao[pessoa].Primeira == oferta)];
        List<PosicaoNaOrdem> daLista = [.. porCurso[oferta].OrderByDescending(posicao => dePrimeiraOpcao.Contains(posicao.InscricaoId))];
        List<Guid> semCurso = [.. porCurso[null].Select(static posicao => posicao.InscricaoId)];

        return semCurso.Count > 0
            ? new ListaDeEsperaImpedida(semCurso)
            : new ListaDeEsperaMontada(oferta, [.. modalidades.Select(modalidade => new ListaDeEsperaDaModalidade(
                modalidade.Codigo, Colocar(daLista.Where(posicao => modalidadesPorInscricao[posicao.InscricaoId].Contains(modalidade.Codigo)), dePrimeiraOpcao)))]);
    }

    private static PreenchimentoDasVagas PreenchimentoDe(VagasDeclaradas vagas) =>
        vagas.Preenchimento ?? throw new InvalidOperationException("A versão publicada não declara o preenchimento das vagas.");

    private static void ExigirOpcoesDeCurso(
        OrdemCalculada ordem, Guid oferta, IReadOnlyDictionary<Guid, OpcoesDeCursoDaInscricao> opcoesPorInscricao)
    {
        foreach (Guid pessoa in ordem.Posicoes.Select(static posicao => posicao.InscricaoId))
        {
            if (!opcoesPorInscricao.TryGetValue(pessoa, out OpcoesDeCursoDaInscricao? opcoes)
                || opcoes.Primeira is null || (opcoes.Primeira != oferta && opcoes.Segunda != oferta))
            {
                throw new InvalidOperationException($"A inscrição {pessoa} não tem a oferta {oferta} entre as opções de curso.");
            }
        }
    }

    private static List<PosicaoNaOrdem> SemVaga(OrdemCalculada ordem, IReadOnlySet<Guid> classificados) =>
        [.. ordem.Posicoes.Where(posicao => !classificados.Contains(posicao.InscricaoId)).OrderBy(static posicao => posicao.Posicao)];

    private static List<ColocacaoNaListaDeEspera> Colocar(IEnumerable<PosicaoNaOrdem> pessoas, HashSet<Guid> dePrimeiraOpcao)
    {
        List<PosicaoNaOrdem> naOrdem = [.. pessoas];
        Dictionary<Guid, int?> empates = naOrdem
            .Where(static posicao => posicao.EmpateSemCriterio is not null)
            .GroupBy(posicao => (dePrimeiraOpcao.Contains(posicao.InscricaoId), posicao.EmpateSemCriterio))
            .Where(static empatadas => empatadas.Skip(1).Any())
            .SelectMany(static (empatadas, indice) => empatadas.Select(posicao => (posicao.InscricaoId, Numero: indice + 1)))
            .ToDictionary(static empate => empate.InscricaoId, static empate => (int?)empate.Numero);
        return [.. naOrdem.Select((posicao, indice) => new ColocacaoNaListaDeEspera(indice + 1, posicao.InscricaoId, empates.GetValueOrDefault(posicao.InscricaoId)))];
    }
}
