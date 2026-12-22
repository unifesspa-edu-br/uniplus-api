namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;

/// <summary>
/// Ocupa as vagas modalidade por modalidade e oferece a vaga sem candidato aos destinos dela antes de passar à modalidade seguinte.
/// </summary>
internal static class RemanejamentoNaHora
{
    internal static ResultadoDaOcupacao Ocupar(IReadOnlyList<ModalidadeAOcupar> modalidades, PessoasDaOferta pessoas)
    {
        List<VagaPreenchida> preenchidas = [];
        Dictionary<string, int> semCandidato = new(StringComparer.Ordinal);
        foreach (ModalidadeAOcupar modalidade in modalidades)
        {
            if (OcuparModalidade(modalidade, pessoas, preenchidas) is VagasEmDisputa disputa)
            {
                return new OcupacaoInterrompidaPorEmpate(preenchidas, semCandidato, disputa, Quantidades(modalidades.Skip(semCandidato.Count + 1)));
            }

            semCandidato[modalidade.Codigo] = VagasRestantes(modalidade, preenchidas);
        }

        return new OcupacaoConcluida(preenchidas, semCandidato);
    }

    // Enquanto as vagas da modalidade são ocupadas, as pessoas só saem da fila: o destino sem candidato continua sem candidato, e
    // percorrer cada um uma única vez equivale a recomeçar pelo primeiro a cada vaga.
    private static VagasEmDisputa? OcuparModalidade(ModalidadeAOcupar modalidade, PessoasDaOferta pessoas, List<VagaPreenchida> preenchidas)
    {
        foreach (string utilizada in modalidade.Destinos.Prepend(modalidade.Codigo))
        {
            if (OcuparPor(utilizada, modalidade, pessoas, preenchidas) is VagasEmDisputa disputa)
            {
                return disputa;
            }
        }

        return null;
    }

    private static VagasEmDisputa? OcuparPor(
        string utilizada, ModalidadeAOcupar modalidade, PessoasDaOferta pessoas, List<VagaPreenchida> preenchidas)
    {
        int restantes = VagasRestantes(modalidade, preenchidas);
        foreach (Guid[] grupo in SemVagaQueConcorremEm(utilizada, pessoas, preenchidas))
        {
            if (grupo.Length > restantes)
            {
                return restantes == 0 ? null : new(modalidade.Codigo, utilizada, restantes, grupo);
            }

            preenchidas.AddRange([.. grupo.Select((pessoa, indice) => new VagaPreenchida(preenchidas.Count + indice + 1, pessoa, modalidade.Codigo, utilizada))]);
            restantes -= grupo.Length;
        }

        return null;
    }

    private static List<Guid[]> SemVagaQueConcorremEm(string modalidade, PessoasDaOferta pessoas, List<VagaPreenchida> preenchidas)
    {
        HashSet<Guid> comVaga = [.. preenchidas.Select(static vaga => vaga.InscricaoId)];
        return [.. pessoas.Grupos
            .Select(grupo => grupo.Where(pessoa => !comVaga.Contains(pessoa) && pessoas.Modalidades[pessoa].Contains(modalidade)).ToArray())
            .Where(static grupo => grupo.Length > 0)];
    }

    private static int VagasRestantes(ModalidadeAOcupar modalidade, List<VagaPreenchida> preenchidas) =>
        modalidade.Quantidade - preenchidas.Count(vaga => string.Equals(vaga.ModalidadeDaVaga, modalidade.Codigo, StringComparison.Ordinal));

    private static Dictionary<string, int> Quantidades(IEnumerable<ModalidadeAOcupar> modalidades) =>
        modalidades.ToDictionary(static modalidade => modalidade.Codigo, static modalidade => modalidade.Quantidade, StringComparer.Ordinal);
}
